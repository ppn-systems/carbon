// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Economy.Death;
using Carbon.Economy.Enchanting;
using Carbon.Economy.Enhancement;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Items.Progression;
using Carbon.Items.Repair;
using Carbon.Primitives.Random;
using Carbon.Creatures.Spawning.Config;
using Carbon.Economy.Config.Modeling;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Progression.Config;

namespace Carbon.BalanceSim;

/// <summary>
/// Plays one average character from level 1 to <see cref="BalanceProfile.TargetLevel"/>, kill by kill, against the
/// real config: land spawn tables and elite/rank rolls (as <c>MonsterSpawnerSystem</c>), kill XP (as the server's kill
/// handler), loot rolls with rank bonus rolls, repair, death gold loss, boss lairs, gear crafted from the drops
/// (<see cref="CraftPlanner"/>), and the real <see cref="ForgeEnhancer"/> and <see cref="Enchanter"/>. Deterministic for a
/// given <see cref="BalanceProfile.RunKey"/>.
/// </summary>
internal sealed class ProgressionSimulator
{
    private const int MaxForgeAttemptsPerHour = 12;
    private const int MaxEnchantsPerHour = 2;
    private const long KeepPerMaterial = 250;
    private const ulong OwnerId = 1UL;
    private const ushort MiningTarget = ushort.MaxValue;

    private readonly BalanceContent _content;
    private readonly BalanceProfile _profile;
    private readonly GameEconomy _economy;
    private readonly ItemRules _rules;
    private readonly ProgressionConfig _progression;
    private readonly CombatModel _combat;
    private readonly CraftPlanner _planner;
    private readonly GearLadder _ladder;
    private readonly GameplayKey _key;
    private readonly List<SpawnTable> _landTables;
    private readonly MonsterDefinition[] _landBosses;
    private readonly BandLedger _ledger;
    private readonly Wallet _wallet;
    private readonly Stockpile _stock = new();
    private readonly CharacterLoadout _hero = new(1);
    private readonly int[] _slotTier = new int[GearLadder.Slots.Length];
    private readonly int[] _slotBest = new int[GearLadder.Slots.Length];
    private readonly int[] _affordable;
    private readonly int[] _firstPiece;
    private readonly int[] _complete;
    private readonly double[] _completeHours;
    private readonly int[] _skipped;
    private readonly int[] _forgeTarget;
    private readonly int[] _fullEnchant;
    private readonly double[] _veinCarry;
    private readonly List<LevelRow> _levels = [];
    private readonly CharacterLoadout?[] _snapshots;
    private DeterministicRandom _random;
    private LootPityState _pity;
    private DerivedCharacterStats _stats;
    private ulong _tick;
    private double _seconds;
    private double _levelStartSeconds;
    private long _xp;
    private int _levelKills;
    private double _levelTtk;
    private double _levelTtd;
    private double _hourDanger;
    private int _hourKills;
    private double _deathCarry;
    private double _bossCarry;
    private double _incomePerHour;
    private int _bossKills;
    private int _bossAbandoned;
    private int _deaths;
    private int _forgeDestroys;
    private ulong _instance = 100UL;
    private double _consumableCarry;
    private readonly List<(ushort Index, int Level)> _farm = [];
    private readonly HashSet<uint> _held = [];

    public ProgressionSimulator(BalanceContent content, BalanceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(profile);
        _content = content;
        _profile = profile;
        _economy = content.Economy;
        _rules = _economy.ItemRules;
        _progression = content.Progression;
        _combat = new CombatModel(content, profile);
        _planner = new CraftPlanner(_economy);
        _ladder = new GearLadder(_economy.Items, profile.TargetLevel);
        _key = RunKey(profile.RunKey);
        _random = new DeterministicRandom(profile.RunKey ^ 0x9E3779B97F4A7C15UL);
        _landTables = [.. content.Creatures.Spawning.SpawnTables];
        _landBosses = [.. content.Creatures.Spawning.LandBossLairs.Select(l => content.Creatures.Catalog.GetDefinition(content.Creatures.Catalog.GetIndex(l.Monster)))];
        _ledger = new BandLedger(_ladder);
        _wallet = new Wallet(OwnerId, _economy.Config.Currencies.GoldCap, _economy.Config.Currencies.DiamondCap, _ledger);
        int tiers = _ladder.TierCount + 1;
        _affordable = new int[tiers];
        _firstPiece = new int[tiers];
        _complete = new int[tiers];
        _completeHours = new double[tiers];
        _skipped = new int[tiers];
        _forgeTarget = new int[tiers];
        _fullEnchant = new int[tiers];
        _veinCarry = new double[profile.Veins.Count];
        _snapshots = new CharacterLoadout?[profile.TargetLevel + 1];
    }

    /// <summary>Gets the gear ladder the run climbs.</summary>
    public GearLadder Ladder => _ladder;

    /// <summary>Gets the fight model.</summary>
    public CombatModel Combat => _combat;

    /// <summary>Builds the gameplay roll key of a run label (the simulator's seed).</summary>
    /// <param name="label">Run label.</param>
    /// <returns>Roll key.</returns>
    public static GameplayKey RunKey(ulong label)
    {
        Span<byte> bytes = stackalloc byte[GameplayKey.SizeInBytes];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes, label);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes[8..], ~label * 0x9E3779B97F4A7C15UL);
        return GameplayKey.FromBytes(bytes);
    }

    /// <summary>Runs the game from level 1.</summary>
    /// <returns>The measurements.</returns>
    public SimulationResult Run()
    {
        this.OnLevelReached();
        double tick = _profile.TickMinutes * 60d;
        double next = tick;
        while (_hero.Level < _profile.TargetLevel)
        {
            this.KillOne();
            if (_seconds >= next)
            {
                this.Tick(tick / 3600d);
                next += tick;
            }
        }

        this.CloseLevel();
        _ledger.Close(_hero.Level, _seconds / 3600d, _wallet.Gold);
        return new SimulationResult
        {
            Profile = _profile,
            Levels = _levels,
            GoldBands = _ledger.Rows,
            GearTiers = [.. Enumerable.Range(1, _ladder.TierCount).Select(t => new GearTierRow(
                t, _ladder.RequiredLevel[t], _ladder.BandEnd(t), _affordable[t], _firstPiece[t], _complete[t], _completeHours[t], _skipped[t], _forgeTarget[t], _fullEnchant[t]))],
            Snapshots = _snapshots,
            Stock = _stock,
            TotalHours = _seconds / 3600d,
            BossKills = _bossKills,
            BossAbandoned = _bossAbandoned,
            Deaths = _deaths,
            ForgeDestroys = _forgeDestroys,
        };
    }

    private void KillOne()
    {
        bool isNight = _random.NextFloat() < _profile.NightShare;
        bool farming = _farm.Count > 0 && _random.NextFloat() < _profile.FarmShare;
        (ushort Index, int Level) target = farming ? _farm[_random.NextInt(0, _farm.Count)] : default;
        if (farming && target.Index == MiningTarget)
        {
            this.Mine(target.Level);
            return;
        }

        int level = farming ? target.Level : _hero.Level;
        (MonsterDefinition def, MonsterRank rank) = farming ? this.Ranked(target.Index, level, isNight) : this.PickMonster(level, isNight);
        ScaledMonsterStats monster = _combat.Monster(def, level, isNight, rank);
        double ttk = _combat.TimeToKill(_hero, in _stats, def, in monster);
        double ttd = _combat.TimeToDie(def, in monster, rank, in _stats);
        _levelKills++;
        _levelTtk += ttk;
        _levelTtd += Math.Min(ttd, 3600d);
        _hourDanger += double.IsPositiveInfinity(ttd) ? 0d : ttk / ttd;
        _hourKills++;
        _seconds += (ttk + _profile.SecondsBetweenKills) / _profile.CombatShare;

        bool elite = def.IsElite || rank >= MonsterRank.Elite;
        this.GrantKill(def, in monster, rank, elite, isNight);
        this.WearWeapon(ttk);
    }

    private (MonsterDefinition Def, MonsterRank Rank) PickMonster(int level, bool isNight)
    {
        MonsterCatalog catalog = _content.Creatures.Catalog;
        for (int attempt = 0; attempt < 64; attempt++)
        {
            SpawnTable table = _landTables[_random.NextInt(0, _landTables.Count)];
            float total = 0f;
            foreach (SpawnTableEntry entry in table.Entries)
            {
                total += Eligible(catalog, entry, level) ? Weight(entry, isNight) : 0f;
            }

            if (total <= 0f)
            {
                continue;
            }

            float roll = _random.NextFloat() * total;
            ushort index = 0;
            foreach (SpawnTableEntry entry in table.Entries)
            {
                if (!Eligible(catalog, entry, level))
                {
                    continue;
                }

                index = catalog.GetIndex(entry.Monster);
                roll -= Weight(entry, isNight);
                if (roll < 0f)
                {
                    break;
                }
            }

            return this.Ranked(index, level, isNight);
        }

        throw new InvalidOperationException($"No land monster spawns at level {level}.");
    }

    // The spawner's elite-variant swap and rank roll for a picked species.
    private (MonsterDefinition Def, MonsterRank Rank) Ranked(ushort index, int level, bool isNight)
    {
        MonsterCatalog catalog = _content.Creatures.Catalog;
        SpawningConfig spawning = _content.Creatures.Spawning;
        float eliteChance = isNight ? spawning.Night.EliteChance : spawning.DayEliteChance;
        if (_random.NextFloat() < eliteChance && catalog.TryGetEliteVariant(index, out ushort eliteIndex) && catalog.GetDefinition(eliteIndex).IsSpawnableAt(level))
        {
            index = eliteIndex;
        }

        MonsterDefinition def = catalog.GetDefinition(index);
        MonsterRank rank = MonsterRankPolicy.RollRank(_content.Creatures.Spawning.Ranks, def.IsBoss, def.IsElite, _combat.DistanceFor(level), isNight, _random.NextFloat());
        return (def, rank);
    }

    // A minute at the veins of a missing ore instead of a fight (veins yield at the profile's gathering rate).
    private void Mine(int vein)
    {
        const double MinuteSeconds = 60d;
        _veinCarry[vein] += _profile.Veins[vein].PerGatherHour / 60d;
        long whole = (long)Math.Floor(_veinCarry[vein]);
        _veinCarry[vein] -= whole;
        _stock.Obtain(_economy.Items.ResolveId(_profile.Veins[vein].Ore), whole);
        _seconds += MinuteSeconds;
    }

    private static bool Eligible(MonsterCatalog catalog, SpawnTableEntry entry, int level) =>
        catalog.TryGetIndex(entry.Monster, out ushort index) && catalog.GetDefinition(index).IsSpawnableAt(level);

    private static float Weight(SpawnTableEntry entry, bool isNight) => isNight ? entry.NightWeight ?? entry.Weight : entry.Weight;

    private void GrantKill(MonsterDefinition def, in ScaledMonsterStats monster, MonsterRank rank, bool elite, bool isNight)
    {
        // XP exactly as the server's kill handler: base from health and level, the rank multiplier, then the level gap.
        uint baseXp = _progression.ComputeBaseKillExperience(monster.MaxHealth, monster.Level, elite, isNight);
        uint ranked = (uint)MathF.Round(baseXp * MonsterRankPolicy.GetExperienceMultiplier(_content.Creatures.Spawning.Ranks, rank));
        _xp += _progression.ScaleKillExperience(ranked, monster.Level, _hero.Level);

        if (_economy.Loot.TryGet(def.LootTableId, out LootTable? table))
        {
            int rolls = 1 + MonsterRankPolicy.GetBonusLootRolls(_content.Creatures.Spawning.Ranks, rank);
            LootContext context = new(monster.Level, _hero.Level, table.IsElite, table.IsBoss);
            Span<LootDrop> drops = stackalloc LootDrop[32];
            for (int r = 0; r < rolls; r++)
            {
                _tick++;
                DeterministicRandom random = LootRoller.CreateRandom(_key, _tick, (ulong)r);
                LootRollOutcome outcome = LootRoller.Roll(table, context, ref random, ref _pity, drops);
                _ = _wallet.TryCredit(CurrencyKind.Gold, outcome.Gold, CurrencyReason.MonsterLoot, _tick);
                _ = _wallet.TryCredit(CurrencyKind.Diamond, outcome.Diamonds, CurrencyReason.MonsterLoot, _tick);
                for (int d = 0; d < outcome.ItemCount; d++)
                {
                    _stock.Obtain(drops[d].ItemId, drops[d].Quantity);
                }
            }
        }

        while (_hero.Level < _profile.TargetLevel && _xp >= _progression.GetXpToNextLevel(_hero.Level))
        {
            _xp -= _progression.GetXpToNextLevel(_hero.Level);
            this.CloseLevel();
            _hero.Level++;
            this.OnLevelReached();
        }
    }

    private void WearWeapon(double fightSeconds)
    {
        ItemSlot weapon = _hero.Weapon;
        if (weapon.IsEmpty || !_economy.Items.TryGet(weapon.ItemId, out ItemCatalogEntry? item) || item.MaxDurability <= 0f)
        {
            return;
        }

        // The server's per-strike wear (ToolUsagePolicy / DurabilityWear) and the blacksmith's full-repair fee.
        int strikes = Math.Max(1, (int)Math.Ceiling(fightSeconds / (_profile.BaseSwingSeconds / Math.Max(1d, _stats.AttackSpeedMultiplier))));
        float loss = ToolUsagePolicy.EvaluateCombatStrike(_rules, in weapon).DurabilityLoss * strikes;
        DurabilityWearOutcome wear = DurabilityWear.Apply(_rules, in weapon, loss);
        ItemSlot worn = wear.Slot;
        if (wear.Broke)
        {
            // Repairs were unaffordable: the weapon is gone and the next pass crafts a new one.
            _slotTier[0] = 0;
            this.Equip(CharacterLoadout.WeaponSlot, ItemSlot.Empty);
            return;
        }

        float max = ItemEnhancementPolicy.GetEffectiveMaxDurability(_rules, _rules.Items.TryGet(worn.ItemId, out ItemArchetype? arch) ? arch : throw new InvalidOperationException(), ItemEnhancementPolicy.GetUpgradeLevel(in worn));
        if (worn.Durability * 100f < max * _economy.Config.PlayerModel.RepairBelowPercent)
        {
            worn = this.Repair(worn);
        }

        _hero.Equipment.SetSlot(CharacterLoadout.WeaponSlot, worn);
    }

    // A full repair (repair.json, ADR-028): at the blacksmith when spare gold covers the fee (materials stay for gear),
    // else at the player's own station with the family materials it has or can make, else the fee from any gold.
    private ItemSlot Repair(ItemSlot worn)
    {
        bool smithQuoted = _rules.Repair.TryQuoteFull(in worn, RepairVenue.Blacksmith, out RepairQuote smith) == RepairError.None;
        if (smithQuoted && smith.GoldFee <= this.Spare() && _wallet.TrySpend(CurrencyKind.Gold, smith.GoldFee, CurrencyReason.Repair, _tick).IsOk)
        {
            return worn with { Durability = smith.NewDurability };
        }

        if (_rules.Repair.TryQuoteFull(in worn, RepairVenue.Station, out RepairQuote station) == RepairError.None)
        {
            List<(uint, long)> materials = [];
            for (int i = 0; i < station.MaterialCount; i++)
            {
                Items.Crafting.RecipeIngredient material = station.GetMaterial(i);
                materials.Add((material.ItemId, material.Quantity));
            }

            if (this.TryBuyFromStock(materials))
            {
                return worn with { Durability = station.NewDurability };
            }
        }

        return smithQuoted && _wallet.TrySpend(CurrencyKind.Gold, smith.GoldFee, CurrencyReason.Repair, _tick).IsOk
            ? worn with { Durability = smith.NewDurability }
            : worn;
    }

    // Uses stocked (or craftable from stock) materials only: no vendor gold for repair materials.
    private bool TryBuyFromStock(IReadOnlyList<(uint ItemId, long Quantity)> wants)
    {
        if (!_planner.TryPlan(_stock, wants, _hero.Level, out CraftPlan plan) || plan.VendorGold > 0 || plan.FeeGold > _wallet.Gold)
        {
            return false;
        }

        if (plan.FeeGold > 0)
        {
            _ = _wallet.TrySpend(CurrencyKind.Gold, plan.FeeGold, CurrencyReason.CraftingFee, _tick);
        }

        plan.Commit();
        return true;
    }

    private void Tick(double hours)
    {
        int level = _hero.Level;
        _incomePerHour = (_incomePerHour * (1d - (0.2d * hours))) + (0.2d * _ledger.LastHourFaucet());

        // Veins mined during the gathering share of the interval.
        for (int v = 0; v < _profile.Veins.Count; v++)
        {
            VeinRate vein = _profile.Veins[v];
            if (vein.MinLevel <= level)
            {
                _veinCarry[v] += vein.PerGatherHour * _profile.GatherShare * hours;
                long whole = (long)Math.Floor(_veinCarry[v]);
                _veinCarry[v] -= whole;
                _stock.Obtain(_economy.Items.ResolveId(vein.Ore), whole);
            }
        }

        this.BuyConsumables(level, hours);
        this.Die(level, hours);
        this.FightBosses(level, hours);
        _farm.Clear();
        this.UpgradeGear();
        this.Forge();
        this.Enchant();
        this.CheckAffordability();
        this.SellSurplus();
        _hourKills = 0;
        _hourDanger = 0d;
    }

    private void BuyConsumables(int level, double hours)
    {
        PlayerModel model = _economy.Config.PlayerModel;
        PlayerStage? stage = model.Stages.FirstOrDefault(s => s.MinLevel <= level && level <= s.MaxLevel);
        if (stage is null)
        {
            return;
        }

        InventoryContainer bag = new(PlayerInventoryLayout.BagLimit);
        _consumableCarry += hours;
        if (_consumableCarry < 1d)
        {
            return;
        }

        _consumableCarry -= 1d;
        foreach (ConsumableUse use in stage.Consumables)
        {
            // Potions and food come out of spare gold: repairs and gear come first.
            if (use.PerHour > 0 && _economy.Items.TryGetByCode(use.Item, out ItemCatalogEntry? item) &&
                _economy.Prices.GetBuyPrice(item.Id, level) * use.PerHour <= this.Spare())
            {
                _ = _economy.Vendor.TryBuy(_wallet, bag, item.Id, use.PerHour, _tick, buyerLevel: level);
                bag.Clear();
            }
        }
    }

    private void Die(int level, double hours)
    {
        // Deaths scale with danger: the share of its health the character loses per fight against the reference half.
        double danger = _hourKills == 0 ? 0d : _hourDanger / _hourKills;
        _deathCarry += _profile.BaseDeathsPerHour * hours * Math.Clamp(danger / 0.5d, 0.25d, 3d);
        while (_deathCarry >= 1d)
        {
            _deathCarry -= 1d;
            _deaths++;
            long loss = DeathGoldPenalty.ComputeLoss(_economy.Config.DeathPenalty, _wallet.Gold, level);
            _ = _wallet.TrySpend(CurrencyKind.Gold, loss, CurrencyReason.DeathDrop, _tick);
            _seconds += _profile.DeathDowntimeSeconds;
        }
    }

    private void FightBosses(int level, double hours)
    {
        _bossCarry += _profile.BossAttemptsPerHour * hours;
        while (_bossCarry >= 1d && _landBosses.Length > 0)
        {
            _bossCarry -= 1d;
            MonsterDefinition boss = _landBosses[_random.NextInt(0, _landBosses.Length)];
            ScaledMonsterStats stats = _combat.Monster(boss, level, isNight: false, MonsterRank.Boss);
            int party = Math.Max(1, _profile.BossPartySize);
            double ttk = _combat.TimeToKill(_hero, in _stats, boss, in stats) / party;
            double ttd = _combat.TimeToDie(boss, in stats, MonsterRank.Boss, in _stats) * party;
            if (ttk > _profile.MaxBossFightSeconds || ttd <= ttk)
            {
                _bossAbandoned++;
                _seconds += 120d;
                continue;
            }

            _bossKills++;
            _seconds += ttk + 120d;
            this.GrantKill(boss, in stats, MonsterRank.Boss, elite: true, isNight: false);
            this.WearWeapon(ttk);
        }
    }

    private void UpgradeGear()
    {
        int level = _hero.Level;
        bool changed = false;
        for (int s = 0; s < GearLadder.Slots.Length; s++)
        {
            bool wanted = false;
            bool equipped = false;
            for (int tier = _ladder.TierCount; tier > _slotTier[s] && !equipped; tier--)
            {
                foreach (ItemCatalogEntry item in _ladder.Candidates(tier, s))
                {
                    if (item.RequiredLevel > level)
                    {
                        this.CraftAhead(item, level);
                        continue;
                    }

                    // The best wearable piece is the one worth farming for; any piece of a tier will do.
                    if (!this.TryBuy([(item.Id, 1L)], level, 0L, farmMissing: !wanted))
                    {
                        wanted = true;
                        continue;
                    }

                    // A skip: the slot jumps past a tier it never held (re-making a broken weapon is not one).
                    if (tier > _slotBest[s] + 1 && _slotBest[s] > 0)
                    {
                        for (int skipped = _slotBest[s] + 1; skipped < tier; skipped++)
                        {
                            _skipped[skipped]++;
                        }
                    }

                    _slotTier[s] = tier;
                    _slotBest[s] = Math.Max(_slotBest[s], tier);
                    this.Equip(CharacterLoadout.SlotOf(GearLadder.Slots[s]), new ItemSlot(item.Id, 1, ++_instance, item.MaxDurability));
                    equipped = true;
                    break;
                }

                if (!equipped)
                {
                    continue;
                }

                if (_firstPiece[tier] == 0)
                {
                    _firstPiece[tier] = level;
                }

                changed = true;
                break;
            }
        }

        if (!changed)
        {
            return;
        }

        int worst = _slotTier.Min();
        for (int tier = 1; tier <= worst; tier++)
        {
            if (_complete[tier] == 0)
            {
                _complete[tier] = level;
                _completeHours[tier] = _seconds / 3600d;
            }
        }
    }

    // With the band's kit done, the next tier's piece is farmed and made ahead in the last 30 % of the band and held
    // until its required level (a piece held earlier than that would be an early-gear violation).
    private void CraftAhead(ItemCatalogEntry item, int level)
    {
        int tier = _ladder.TierAt(level);
        int lookahead = (int)Math.Ceiling(BalanceAnalysis.TierTimingTolerance * (_ladder.RequiredLevel[tier + 1] - _ladder.RequiredLevel[tier]));
        if (!this.KitDone || item.RequiredLevel > level + lookahead || _held.Contains(item.Id) || item.Tier != tier + 1)
        {
            return;
        }

        if (this.TryBuy([(item.Id, 1L)], _economy.Config.MaxLevel, 0L, farmMissing: true))
        {
            _stock.Obtain(item.Id, 1);
            _ = _held.Add(item.Id);
        }
    }

    // Forging and enchanting start once every slot holds the current band's tier: the kit comes first.
    private bool KitDone => _slotTier.Min() >= _ladder.TierAt(_hero.Level);

    private void Forge()
    {
        int tier = this.KitDone ? _slotTier[0] : 0;
        for (int attempt = 0; attempt < MaxForgeAttemptsPerHour && tier > 0; attempt++)
        {
            ItemSlot weapon = _hero.Weapon;
            byte upgrade = ItemEnhancementPolicy.GetUpgradeLevel(in weapon);
            if (weapon.IsEmpty || upgrade >= _profile.ForgeTarget || !ItemEnhancementPolicy.TryGetStep(_rules, in weapon, out EnhancementStep? step))
            {
                return;
            }

            uint protection = this.PickProtection(step);
            List<(uint, long)> wants = [];
            foreach (Items.Crafting.RecipeIngredient material in step.MaterialSpan)
            {
                wants.Add((material.ItemId, material.Quantity));
            }

            if (protection != 0U)
            {
                wants.Add((protection, 1L));
            }

            if (!this.TryBuy(wants, _hero.Level, step.Gold, farmMissing: true))
            {
                return;
            }

            InventoryContainer work = new(16);
            work.SetSlot(0, weapon);
            int slot = 1;
            foreach ((uint id, long quantity) in wants)
            {
                work.SetSlot(slot++, new ItemSlot(id, (int)quantity));
            }

            _tick++;
            DeterministicRandom random = ForgeEnhancer.CreateRandom(_key, _tick, OwnerId, _tick);
            ForgeAttempt result = ForgeEnhancer.TryEnhance(_rules, _wallet, work, 0, protection, ref random, _tick);
            if (result.Status != OpStatus.Ok)
            {
                throw new InvalidOperationException($"Forge refused with {result.Status} after the simulator paid for it.");
            }

            if (result.IsDestroyed)
            {
                _forgeDestroys++;
                _slotTier[0] = 0;
                this.Equip(CharacterLoadout.WeaponSlot, ItemSlot.Empty);
                return;
            }

            this.Equip(CharacterLoadout.WeaponSlot, work.GetSlot(0));
            if (result.NewLevel >= _profile.ForgeTarget && _forgeTarget[tier] == 0)
            {
                _forgeTarget[tier] = _hero.Level;
            }
        }
    }

    // The simulator's scroll policy (UpgradeCostModel.Protection), when the player can get the scroll.
    private uint PickProtection(EnhancementStep step)
    {
        uint scroll = UpgradeCostModel.Protection(_rules, step);
        return scroll != 0U && _planner.TryPlan(_stock, [(scroll, 1L)], _hero.Level, out CraftPlan plan) && plan.Gold <= this.Spare() ? scroll : 0U;
    }

    private void Enchant()
    {
        int tier = this.KitDone ? _slotTier[0] : 0;
        EnchantmentCatalog catalog = _rules.Enchantments;
        for (int n = 0; n < MaxEnchantsPerHour && tier > 0; n++)
        {
            ItemSlot weapon = _hero.Weapon;
            if (weapon.IsEmpty || weapon.Enchantments.Count >= catalog.GetMaxLines(tier))
            {
                return;
            }

            uint scroll = UpgradeCostModel.CheapestScroll(catalog, tier);
            if (scroll == 0U || !this.TryBuy([(scroll, 1L)], _hero.Level, Enchanter.GetEnchantGold(_rules, in weapon)))
            {
                return;
            }

            InventoryContainer work = new(4);
            work.SetSlot(0, weapon);
            work.SetSlot(1, new ItemSlot(scroll, 1));
            _tick++;
            DeterministicRandom random = Enchanter.CreateRandom(_key, _tick, OwnerId, _tick);
            EnchantAttempt attempt = Enchanter.TryApply(_rules, _wallet, work, 0, 0U, EnchantAction.Enchant, scroll, 0, ref random, _tick);
            this.Equip(CharacterLoadout.WeaponSlot, work.GetSlot(0));
            if (!attempt.IsOk)
            {
                _stock.Obtain(scroll, work.CountItem(scroll));
                return;
            }

            if (work.GetSlot(0).Enchantments.Count >= catalog.GetMaxLines(tier) && _fullEnchant[tier] == 0)
            {
                _fullEnchant[tier] = _hero.Level;
            }
        }
    }

    // Plans the items and, when the wallet covers the plan plus `extraGold` and keeps the reserve for upgrades, pays
    // the fees and vendor gold and hands the items over (taken from the stockpile, crafted or bought). Gear itself is
    // not held back by the reserve.
    private bool TryBuy(IReadOnlyList<(uint ItemId, long Quantity)> wants, int level, long extraGold, bool farmMissing = false)
    {
        if (!_planner.TryPlan(_stock, wants, level, out CraftPlan plan))
        {
            if (farmMissing && plan.Missing != 0U && this.FarmSource(plan.Missing) is { } source && !_farm.Contains(source))
            {
                _farm.Add(source);
            }

            return false;
        }

        long spare = extraGold > 0 ? this.Spare() : _wallet.Gold;
        if (plan.Gold + extraGold > spare)
        {
            return false;
        }

        if (plan.FeeGold > 0)
        {
            _ = _wallet.TrySpend(CurrencyKind.Gold, plan.FeeGold, CurrencyReason.CraftingFee, _tick);
        }

        if (plan.VendorGold > 0)
        {
            _ = _wallet.TrySpend(CurrencyKind.Gold, plan.VendorGold, CurrencyReason.VendorPurchase, _tick);
        }

        plan.Commit();
        return true;
    }

    // Where to farm a missing material: its veins when it is a vein ore, else the land monster species (or the base of
    // the elite variant) whose loot table drops it at the highest level up to the character's own. Boss-only drops
    // come from the lair attempts instead.
    private (ushort Index, int Level)? FarmSource(uint itemId)
    {
        for (int v = 0; v < _profile.Veins.Count; v++)
        {
            if (_profile.Veins[v].MinLevel <= _hero.Level && _economy.Items.ResolveId(_profile.Veins[v].Ore) == itemId)
            {
                return (MiningTarget, v);
            }
        }

        MonsterCatalog catalog = _content.Creatures.Catalog;
        (ushort Index, int Level)? best = null;
        foreach (SpawnTable spawnTable in _landTables)
        {
            foreach (SpawnTableEntry entry in spawnTable.Entries)
            {
                ushort index = catalog.GetIndex(entry.Monster);
                foreach (ushort source in catalog.TryGetEliteVariant(index, out ushort elite) ? new[] { index, elite } : [index])
                {
                    MonsterDefinition def = catalog.GetDefinition(source);
                    if (!_economy.Loot.TryGet(def.LootTableId, out LootTable? table))
                    {
                        continue;
                    }

                    for (int level = Math.Min(_hero.Level, Math.Min(def.MaxLevel, table.MaxLevel)); level >= Math.Max(def.MinLevel, table.MinLevel); level--)
                    {
                        if (best is { } found && found.Level >= level)
                        {
                            break;
                        }

                        if (catalog.GetDefinition(index).IsSpawnableAt(level) && Drops(table, itemId, level))
                        {
                            best = (index, level);
                            break;
                        }
                    }
                }
            }
        }

        return best;
    }

    private static bool Drops(LootTable table, uint itemId, int level)
    {
        foreach (LootEntry entry in table.Guaranteed)
        {
            if (entry.ItemId == itemId && entry.AllowsLevel(level))
            {
                return true;
            }
        }

        foreach (LootEntry entry in table.Weighted)
        {
            if (entry.ItemId == itemId && entry.AllowsLevel(level) && entry.Weight > 0)
            {
                return true;
            }
        }

        return false;
    }

    private long Spare() => Math.Max(0L, _wallet.Gold - (long)(_incomePerHour * _profile.ReserveHours));

    private void CheckAffordability()
    {
        // Before a tier's required level: could the whole kit be made right now? (Recipe unlock levels ignored.)
        for (int tier = 2; tier <= _ladder.TierCount; tier++)
        {
            if (_affordable[tier] != 0 || _firstPiece[tier] != 0 || _ladder.RequiredLevel[tier] <= _hero.Level)
            {
                continue;
            }

            List<(uint, long)> kit = [];
            for (int s = 0; s < GearLadder.Slots.Length; s++)
            {
                if (_ladder.Kit(tier, s) is { } item)
                {
                    kit.Add((item.Id, 1L));
                }
            }

            if (_planner.TryPlan(_stock, kit, _economy.Config.MaxLevel, out CraftPlan plan) && plan.Gold <= _wallet.Gold)
            {
                _affordable[tier] = _hero.Level;
            }
        }
    }

    private void SellSurplus()
    {
        foreach ((uint id, long count) in _stock.Held())
        {
            if (!_economy.Items.TryGet(id, out ItemCatalogEntry? item))
            {
                continue;
            }

            long keep = item.Category == ItemCategory.Resource ? KeepPerMaterial : _held.Contains(id) ? 1L : 0L;
            long sell = count - keep;
            long price = _economy.Prices.GetSellPrice(id);
            if (sell <= 0 || price <= 0)
            {
                continue;
            }

            _stock.Sell(id, sell);
            _ = _wallet.TryCredit(CurrencyKind.Gold, sell * price, CurrencyReason.VendorSale, _tick);
        }
    }

    private void Equip(int slot, ItemSlot item)
    {
        _hero.Equipment.SetSlot(slot, item);
        _stats = _combat.Stats(_hero);
    }

    private void OnLevelReached()
    {
        _hero.AllocateAttributes(_progression, _profile.AttributeSplit);
        _stats = _combat.Stats(_hero);
        _ledger.Close(_hero.Level - 1, _seconds / 3600d, _wallet.Gold);
        if (_hero.Level == 1 || _ladder.RequiredLevel.Contains(_hero.Level))
        {
            this.UpgradeGear();
        }

        _levelStartSeconds = _seconds;
        _levelKills = 0;
        _levelTtk = 0d;
        _levelTtd = 0d;
        _snapshots[_hero.Level] = _hero.Clone();
    }

    private void CloseLevel()
    {
        string gear = string.Join('/', _slotTier.Select(t => t.ToString(CultureInfo.InvariantCulture)));
        ItemSlot weapon = _hero.Weapon;
        _snapshots[_hero.Level] = _hero.Clone();
        _levels.Add(new LevelRow(
            _hero.Level,
            _levelStartSeconds / 3600d,
            (_seconds - _levelStartSeconds) / 3600d,
            _levelKills,
            _levelKills == 0 ? 0d : _levelTtk / _levelKills,
            _levelKills == 0 ? 0d : _levelTtd / _levelKills,
            _wallet.Gold,
            gear,
            ItemEnhancementPolicy.GetUpgradeLevel(in weapon),
            weapon.Enchantments.Count));
    }
}
