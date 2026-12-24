// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning.Config;
using Carbon.Economy;
using Carbon.Economy.Config.Modeling;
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
using Carbon.Primitives.Random;
using Carbon.Progression.Config;

namespace Carbon.BalanceSim;

/// <summary>
/// Plays one average character from equivalent stage 1 (<c>Power = 100</c>) to <see cref="BalanceProfile.TargetLevel"/>,
/// kill by kill, against the real ADR-080 config: land spawn tables and elite/rank rolls, uncapped <c>SM + TN</c> kill
/// rewards, Power Realm-gated 9-attribute TN allocation, 7-rank timed skill training, loot rolls with rank bonus rolls,
/// repair, death gold loss, boss lairs, sequential tier gear + accessories crafted without level locks, stock-first
/// alchemy/station crafting of potions, scrolls and masonry, and the real <see cref="ForgeEnhancer"/> and
/// <see cref="Enchanter"/>. Deterministic for a given <see cref="BalanceProfile.RunKey"/>.
/// </summary>
internal sealed class ProgressionSimulator
{
    private const int MaxForgeAttemptsPerHour = 12;
    private const int MaxEnchantsPerHour = 2;
    private const int MaxSimulationSteps = 180_000;
    private const int ReachStages = 3;
    private const ulong OwnerId = 1UL;

    // Surplus stockpile sinks a survival/dungeon player crafts periodically once materials exceed Workshop.SurplusCraftFloor.
    private static readonly (string Code, int BatchPerHour, bool AllowVendorHerbs)[] s_stockConsumableCrafts =
    [
        ("hand_torch", 12, false),
        ("stone_brick", 30, false),
        ("greater_health_potion", 32, false),
        ("soul_lantern", 16, false),
        ("ember_tonic", 32, false),
        ("dungeon_ward_elixir", 20, false),
        ("small_health_potion", 10, true),
        ("slime_jelly_preserve", 6, true),
        ("mana_tonic", 8, true),
        ("resin_salve", 6, true),
        ("home_recall_scroll", 6, false),
    ];

    // Surplus alchemy transmutations into enchanting and forge scrolls that stay in the stockpile for Forge()/Enchant().
    private static readonly (string Code, int BatchPerHour, long MaxHeld)[] s_stockScrollCrafts =
    [
        ("enchant_scroll_minor", 4, 16),
        ("enchant_scroll_greater", 12, 40),
        ("enchant_scroll_ancient", 8, 24),
        ("blessed_forge_scroll", 10, 32),
    ];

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
    private readonly CharacterState _state;
    private readonly Purse _purse;
    private readonly Training _training;
    private readonly RunRecord _record;
    private readonly FarmPlan _farmPlan;
    private readonly Workshop _workshop;
    private readonly RepairBench _bench;
    private readonly Wardrobe _wardrobe;
    private readonly int[] _forgeTarget;
    private readonly int[] _fullEnchant;
    private readonly double[] _veinCarry;
    private DeterministicRandom _random;
    private LootPityState _pity;
    private double _hourDanger;
    private int _hourKills;
    private double _deathCarry;
    private double _bossCarry;
    private int _bossKills;
    private int _bossAbandoned;
    private int _deaths;
    private int _forgeDestroys;
    private double _consumableCarry;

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
        _ladder = new GearLadder(_economy.Items, profile.TargetLevel, _economy.ItemRules.ItemSets);
        _key = RunKey(profile.RunKey);
        _random = new DeterministicRandom(profile.RunKey ^ 0x9E3779B97F4A7C15UL);
        _landTables = [.. content.Creatures.Spawning.SpawnTables];
        _landBosses = [.. content.Creatures.Spawning.LandBossLairs.Select(l => content.Creatures.Catalog.GetDefinition(content.Creatures.Catalog.GetIndex(l.Monster)))];
        _ledger = new BandLedger(_ladder);
        _state = new CharacterState(_combat, new Wallet(OwnerId, _economy.Config.Currencies.GoldCap, _economy.Config.Currencies.DiamondCap, _ledger));
        _purse = new Purse(profile, _economy, _state, _ledger);
        _training = new Training(profile, _progression, _state);
        _record = new RunRecord(profile, _progression, _state);
        _farmPlan = new FarmPlan(content, profile, _ladder, _planner, _state);
        _workshop = new Workshop(_economy, _planner, _state, _purse, _farmPlan);
        _bench = new RepairBench(profile, _economy, _state, _workshop);
        _wardrobe = new Wardrobe(profile, _economy, _ladder, _planner, _state, _purse, _workshop, _farmPlan);
        int tiers = _ladder.TierCount + 1;
        _forgeTarget = new int[tiers];
        _fullEnchant = new int[tiers];
        _veinCarry = new double[profile.Veins.Count];
    }

    /// <summary>Gets the gear ladder the run climbs.</summary>
    public GearLadder Ladder => _ladder;

    /// <summary>Gets the simulated character.</summary>
    internal CharacterState State => _state;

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

    /// <summary>Runs the game from stage 1 (<c>Power = 100</c>) to <see cref="BalanceProfile.TargetLevel"/>.</summary>
    /// <returns>The measurements.</returns>
    public SimulationResult Run()
    {
        this.OnLevelReached();
        _record.Start();
        double tick = _profile.TickMinutes * 60d;
        double next = tick;
        int steps = 0;
        while (_state.Hero.Level < _profile.TargetLevel && steps++ < MaxSimulationSteps)
        {
            this.KillOne();
            if (_state.Seconds >= next)
            {
                this.Tick(tick / 3600d);
                next += tick;
            }
        }

        _training.Advance();
        _training.SpendPotential();
        _record.CloseLevel(_wardrobe.GearText());
        _ledger.Close(_state.Hero.Level, _state.Seconds / 3600d, _state.Wallet.Gold);
        PowerRealmTierConfig finalRealm = _progression.PowerRealms.Resolve(_state.Hero.Power);
        return new SimulationResult
        {
            Profile = _profile,
            Levels = _record.Levels,
            GoldBands = _ledger.Rows,
            GearTiers = [.. Enumerable.Range(1, _ladder.TierCount).Select(t => _wardrobe.Row(t, _forgeTarget[t], _fullEnchant[t]))],
            Snapshots = _record.Snapshots,
            RealmReachHours = _record.RealmReachHours,
            RealmReachKills = _record.RealmReachKills,
            RealmSnapshots = _record.RealmSnapshots,
            RealmSkillRanks = _record.RealmSkillRanks,
            Stock = _state.Stock,
            TotalHours = _state.Seconds / 3600d,
            FinalPower = _state.Hero.Power,
            FinalPotential = _state.Hero.Potential + _training.ReservedPotential,
            FinalSpentPotential = _state.Hero.SpentPotential + _training.SpentOnSkills,
            FinalRealmTier = finalRealm.Tier,
            FinalRealmCode = finalRealm.Code,
            SkillsTrained = _training.SkillsTrained,
            HighestSkillRank = _training.HighestRank,
            BossKills = _bossKills,
            BossAbandoned = _bossAbandoned,
            Deaths = _deaths,
            ForgeDestroys = _forgeDestroys,
        };
    }

    private void KillOne()
    {
        bool isNight = _random.NextFloat() < _profile.NightShare;
        int targetKitTier = Math.Min(_ladder.TierCount, _wardrobe.LowestBest + 1);
        bool behindOnKit = _wardrobe.LowestBest < _ladder.TierCount &&
            _state.Hero.Level > (targetKitTier < _ladder.TierCount ? _ladder.BandEnd(targetKitTier) : _ladder.RequiredLevel[targetKitTier] + 15);
        double farmChance = behindOnKit ? Math.Max(_profile.FarmShare, 0.85d) : _profile.FarmShare;
        bool farming = _farmPlan.Targets.Count > 0 && _random.NextFloat() < farmChance;
        (ushort Index, int Level) target = farming ? _farmPlan.Targets[_random.NextInt(0, _farmPlan.Targets.Count)] : default;
        if (farming && target.Index == FarmPlan.MiningTarget)
        {
            this.Mine(target.Level);
            return;
        }

        int level = farming ? target.Level : _state.Hero.Level;
        (MonsterDefinition def, MonsterRank rank) = farming ? this.Ranked(target.Index, level, isNight) : this.PickMonster(level, isNight);
        ScaledMonsterStats monster = _combat.Monster(def, level, isNight, rank);
        double ttk = _combat.TimeToKill(_state.Hero, in _state.Stats, def, in monster);
        double ttd = _combat.TimeToDie(def, in monster, rank, in _state.Stats);
        _record.CountKill(ttk, ttd);
        _hourDanger += double.IsPositiveInfinity(ttd) ? 0d : ttk / ttd;
        _hourKills++;
        _state.Seconds += (ttk + _profile.SecondsBetweenKills) / _profile.CombatShare;

        this.GrantKill(def, in monster, rank, isNight);
        this.Wear(ttk);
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
        _state.Stock.Obtain(_economy.Items.ResolveId(_profile.Veins[vein].Ore), whole);
        _state.Seconds += MinuteSeconds;
    }

    private static bool Eligible(MonsterCatalog catalog, SpawnTableEntry entry, int level) =>
        catalog.TryGetIndex(entry.Monster, out ushort index) && catalog.GetDefinition(index).IsSpawnableAt(level);

    private static float Weight(SpawnTableEntry entry, bool isNight) => isNight ? entry.NightWeight ?? entry.Weight : entry.Weight;

    private void GrantKill(MonsterDefinition def, in ScaledMonsterStats monster, MonsterRank rank, bool isNight, int partyDivisor = 1)
    {
        // ADR-080: uncapped SM + TN reward from the monster's finite ExperiencePool, proportional to damage share in a party.
        int attackerStage = _progression.GetEquivalentStage(_state.Hero.Power);
        float rankXp = MonsterRankPolicy.GetExperienceMultiplier(_content.Creatures.Spawning.Ranks, rank);
        ulong ranked = _progression.ComputeRankedKillReward(monster.MaxHealth, monster.Level, rankXp, isNight);
        ulong reward = Math.Max(1UL, _progression.ScaleKillReward(ranked, monster.Level, attackerStage) / (ulong)Math.Max(1, partyDivisor));
        _state.Hero.Power = _state.Hero.Power <= ulong.MaxValue - reward ? _state.Hero.Power + reward : ulong.MaxValue;

        _training.Receive(reward);

        if (_economy.Loot.TryGet(def.LootTableId, out LootTable? table))
        {
            int rolls = 1 + MonsterRankPolicy.GetBonusLootRolls(_content.Creatures.Spawning.Ranks, rank);
            LootContext context = new(monster.Level, attackerStage, table.IsElite, table.IsBoss);
            Span<LootDrop> drops = stackalloc LootDrop[32];
            for (int r = 0; r < rolls; r++)
            {
                _state.Tick++;
                DeterministicRandom random = LootRoller.CreateRandom(_key, _state.Tick, (ulong)r);
                LootRollOutcome outcome = LootRoller.Roll(table, context, ref random, ref _pity, drops);
                _ = _state.Wallet.TryCredit(CurrencyKind.Gold, outcome.Gold, CurrencyReason.MonsterLoot, _state.Tick);
                _ = _state.Wallet.TryCredit(CurrencyKind.Diamond, outcome.Diamonds, CurrencyReason.MonsterLoot, _state.Tick);
                for (int d = 0; d < outcome.ItemCount; d++)
                {
                    _state.Stock.Obtain(drops[d].ItemId, drops[d].Quantity);
                }
            }
        }

        PowerRealmTierConfig realm = _progression.PowerRealms.Resolve(_state.Hero.Power);
        if (_record.IsNewRealm(realm.Tier))
        {
            _training.Advance();
            _training.SpendPotential();
            _record.ReachRealm(realm.Tier, _training.HighestRank);
        }

        int newStage = Math.Min(_profile.TargetLevel, _progression.GetEquivalentStage(_state.Hero.Power));
        while (_state.Hero.Level < newStage)
        {
            _record.CloseLevel(_wardrobe.GearText());
            _state.Hero.Level++;
            this.OnLevelReached();
        }
    }

    private void Tick(double hours)
    {
        int level = _state.Hero.Level;
        _purse.EstimateIncome(hours);

        _training.Advance();
        _training.SpendPotential();

        // Surface foliage and zone veins gathered during the gathering share of the interval.
        int minTierStage = _ladder.RequiredLevel[Math.Clamp(_wardrobe.LowestWorn, 1, _ladder.TierCount)];
        int eligibleVeins = 0;
        for (int v = 0; v < _profile.Veins.Count; v++)
        {
            VeinRate vein = _profile.Veins[v];
            if (vein.MinLevel <= level + ReachStages && (v < 2 || vein.MinLevel >= minTierStage || _state.Stock.Count(_economy.Items.ResolveId(vein.Ore)) < Purse.KeepPerMaterial))
            {
                eligibleVeins++;
            }
        }

        if (eligibleVeins > 0)
        {
            double sharePerVein = _profile.GatherShare / eligibleVeins;
            for (int v = 0; v < _profile.Veins.Count; v++)
            {
                VeinRate vein = _profile.Veins[v];
                uint itemId = _economy.Items.ResolveId(vein.Ore);
                if (vein.MinLevel <= level + ReachStages && (v < 2 || vein.MinLevel >= minTierStage || _state.Stock.Count(itemId) < Purse.KeepPerMaterial))
                {
                    _veinCarry[v] += vein.PerGatherHour * sharePerVein * hours;
                    long whole = (long)Math.Floor(_veinCarry[v]);
                    _veinCarry[v] -= whole;
                    _state.Stock.Obtain(itemId, whole);
                }
            }
        }

        this.Die(level, hours);
        this.FightBosses(level, hours);
        _purse.SellSurplus();
        _farmPlan.Clear();
        _farmPlan.BankExpiringKitMaterials(_wardrobe.LowestBest);
        this.PreCraftTargetKitReagents();
        _wardrobe.UpgradeGear();
        _wardrobe.UpgradeAccessories();
        this.Forge();
        this.Enchant();
        this.CraftStockpileSupplies(level, hours);
        _purse.SellSurplus();
        _hourKills = 0;
        _hourDanger = 0d;
    }

    private void CraftStockpileSupplies(int level, double hours)
    {
        _consumableCarry += hours;
        if (_consumableCarry < 1d)
        {
            return;
        }

        _consumableCarry -= 1d;
        long floor = _wardrobe.LowestBest >= _ladder.TierCount ? 10L : Workshop.SurplusCraftFloor;

        // Transmute surplus forge_ward_scroll drops into blessed_forge_scroll with a low floor on the scroll itself.
        if (_economy.Items.TryGetByCode("blessed_forge_scroll", out ItemCatalogEntry? blessedScroll))
        {
            for (int n = 0; n < 12 && _state.Stock.Count(blessedScroll.Id) < 32; n++)
            {
                if (!_workshop.TryCraftForStock(blessedScroll.Id, resourceFloor: 5L))
                {
                    break;
                }
            }
        }

        // First craft alchemy scrolls from surplus monster drops so Forge() and Enchant() consume them before vendor gold.
        foreach ((string code, int maxPerHour, long maxHeld) in s_stockScrollCrafts)
        {
            if (!_economy.Items.TryGetByCode(code, out ItemCatalogEntry? scroll))
            {
                continue;
            }

            for (int n = 0; n < maxPerHour && _state.Stock.Count(scroll.Id) < maxHeld; n++)
            {
                if (!_workshop.TryCraftForStock(scroll.Id, floor))
                {
                    break;
                }
            }
        }

        // Next craft potions, tonics, dungeon wards, lanterns and station/base masonry from surplus materials.
        foreach ((string code, int maxPerHour, bool allowHerbs) in s_stockConsumableCrafts)
        {
            if (!_economy.Items.TryGetByCode(code, out ItemCatalogEntry? item))
            {
                continue;
            }

            for (int n = 0; n < maxPerHour; n++)
            {
                if (!_workshop.TryBuyFromStock([(item.Id, 1L)], spareGoldOnly: true, resourceFloor: floor, allowVendorHerbs: allowHerbs))
                {
                    break;
                }
            }
        }

        // Finally buy stage consumables from the vendor out of spare gold.
        int stageLevel = Math.Clamp(level, 1, _economy.Config.MaxLevel);
        PlayerModel model = _economy.Config.PlayerModel;
        PlayerStage? stage = model.Stages.FirstOrDefault(s => s.MinLevel <= stageLevel && stageLevel <= s.MaxLevel);
        if (stage is null)
        {
            return;
        }

        InventoryContainer bag = new(PlayerInventoryLayout.BagLimit);
        foreach (ConsumableUse use in stage.Consumables)
        {
            if (use.PerHour > 0 && _economy.Items.TryGetByCode(use.Item, out ItemCatalogEntry? item) &&
                _economy.Prices.GetBuyPrice(item.Id, stageLevel) * use.PerHour <= _purse.Spare())
            {
                _ = _economy.Vendor.TryBuy(_state.Wallet, bag, item.Id, use.PerHour, _state.Tick, buyerLevel: stageLevel);
                bag.Clear();
            }
        }
    }

    private void Die(int level, double hours)
    {
        // Deaths scale with danger: the share of its health the character loses per fight against the reference half.
        double danger = _hourKills == 0 ? 0d : _hourDanger / _hourKills;
        _deathCarry += _profile.BaseDeathsPerHour * hours * Math.Clamp(danger / 0.5d, 0.25d, 3d);
        int clampedLevel = Math.Clamp(level, 1, _economy.Config.MaxLevel);
        while (_deathCarry >= 1d)
        {
            _deathCarry -= 1d;
            _deaths++;
            long loss = DeathGoldPenalty.ComputeLoss(_economy.Config.DeathPenalty, _state.Wallet.Gold, clampedLevel);
            _ = _state.Wallet.TrySpend(CurrencyKind.Gold, loss, CurrencyReason.DeathDrop, _state.Tick);
            _state.Seconds += _profile.DeathDowntimeSeconds;
        }
    }

    private void FightBosses(int level, double hours)
    {
        _bossCarry += _profile.BossAttemptsPerHour * hours;
        while (_bossCarry >= 1d && _landBosses.Length > 0)
        {
            _bossCarry -= 1d;
            MonsterDefinition boss = this.PickBoss(level);
            ScaledMonsterStats stats = _combat.Monster(boss, level, isNight: false, MonsterRank.Boss);
            int party = Math.Max(1, _profile.BossPartySize);
            double ttk = _combat.TimeToKill(_state.Hero, in _state.Stats, boss, in stats) / party;
            double ttd = _combat.TimeToDie(boss, in stats, MonsterRank.Boss, in _state.Stats) * party;
            if (ttk > _profile.MaxBossFightSeconds || ttd <= ttk)
            {
                _bossAbandoned++;
                _state.Seconds += 120d;
                continue;
            }

            _bossKills++;
            _state.Seconds += ttk + 120d;
            this.GrantKill(boss, in stats, MonsterRank.Boss, isNight: false, partyDivisor: party);
            this.Wear(ttk);
        }
    }

    private MonsterDefinition PickBoss(int level)
    {
        if (_farmPlan.WantedBossDrop != 0U)
        {
            foreach (MonsterDefinition candidate in _landBosses)
            {
                if (_economy.Loot.TryGet(candidate.LootTableId, out LootTable? table) && FarmPlan.Drops(table, _farmPlan.WantedBossDrop, level))
                {
                    return candidate;
                }
            }
        }

        return _landBosses[_random.NextInt(0, _landBosses.Length)];
    }

    // Incrementally refines and smelts craftable sub-ingredients (ingots, stone_core, ash_essence, hides, toxins)
    // one unit at a time into the stockpile for the active target kit tier so high-quantity pieces (e.g. chitin_cuirass)
    // never require holding 900+ raw reagents in a single atomic transaction.
    private void PreCraftTargetKitReagents()
    {
        int targetKitTier = Math.Min(_ladder.TierCount, _wardrobe.LowestBest + 1);
        long safeRepairGold = _purse.WeaponRepairReserve() * 2L;
        for (int s = 0; s < GearLadder.Slots.Length; s++)
        {
            int nextTier = _wardrobe.NextTier(s, targetKitTier);
            if (nextTier > targetKitTier || _wardrobe.TierOf(s) >= targetKitTier)
            {
                continue;
            }

            IReadOnlyList<ItemCatalogEntry> candidates = _wardrobe.Candidates(nextTier, s);

            if (candidates.Count == 0)
            {
                continue;
            }

            ItemCatalogEntry targetPiece = candidates[0];
            Items.Crafting.CraftingRecipe? gearRecipe = null;
            foreach (Items.Crafting.CraftingRecipe candidateRecipe in _economy.Recipes.All)
            {
                if (candidateRecipe.Output.ItemId == targetPiece.Id)
                {
                    gearRecipe = candidateRecipe;
                    break;
                }
            }

            if (gearRecipe is null)
            {
                continue;
            }

            foreach (Items.Crafting.RecipeIngredient ing in gearRecipe.Ingredients)
            {
                if (!_planner.IsCraftable(ing.ItemId))
                {
                    if (_state.Stock.Count(ing.ItemId) < ing.Quantity)
                    {
                        _farmPlan.Queue(ing.ItemId);
                    }

                    continue;
                }

                int safety = 0;
                while (_state.Stock.Count(ing.ItemId) < ing.Quantity && safety++ < 64)
                {
                    if (!_planner.TryPlanCraft(_state.Stock, ing.ItemId, 1L, _state.Hero.Level, out CraftPlan plan, allowVendorBuy: false, scoreSource: _farmPlan.Score) ||
                        plan.VendorGold > 50L ||
                        _state.Wallet.Gold - plan.Gold < safeRepairGold)
                    {
                        if (plan.Missing != 0U)
                        {
                            _farmPlan.Queue(plan.Missing);
                        }

                        break;
                    }

                    _workshop.PayAndCommit(plan);
                }
            }
        }
    }

    private void Forge()
    {
        int tier = _wardrobe.WeaponTier;
        int targetUpgrade = _wardrobe.KitDone ? _profile.ForgeTarget : Math.Min(5, _profile.ForgeTarget);
        for (int attempt = 0; attempt < MaxForgeAttemptsPerHour && tier > 0; attempt++)
        {
            ItemSlot weapon = _state.Hero.Weapon;
            byte upgrade = ItemEnhancementPolicy.GetUpgradeLevel(in weapon);
            if (weapon.IsEmpty || upgrade >= targetUpgrade || !ItemEnhancementPolicy.TryGetStep(_rules, in weapon, out EnhancementStep? step))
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

            if (!_workshop.TryBuy(wants, _state.Hero.Level, step.Gold, farmMissing: _wardrobe.WeaponTier == _ladder.TierCount))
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

            _state.Tick++;
            DeterministicRandom random = ForgeEnhancer.CreateRandom(_key, _state.Tick, OwnerId, _state.Tick);
            ForgeAttempt result = ForgeEnhancer.TryEnhance(_rules, _state.Wallet, work, 0, protection, ref random, _state.Tick);
            if (result.Status != OpStatus.Ok)
            {
                throw new InvalidOperationException($"Forge refused with {result.Status} after the simulator paid for it.");
            }

            if (result.IsDestroyed)
            {
                _forgeDestroys++;
                _wardrobe.LoseWeapon();
                return;
            }

            _state.Equip(CharacterLoadout.WeaponSlot, work.GetSlot(0));
            if (result.NewLevel >= _profile.ForgeTarget && _forgeTarget[tier] == 0)
            {
                _forgeTarget[tier] = _state.Hero.Level;
            }
        }
    }

    // The simulator's scroll policy (UpgradeCostModel.Protection), when the player can get the scroll.
    private uint PickProtection(EnhancementStep step)
    {
        uint scroll = UpgradeCostModel.Protection(_rules, step);
        return scroll != 0U && _planner.TryPlan(_state.Stock, [(scroll, 1L)], _state.Hero.Level, out CraftPlan plan) && plan.Gold <= _purse.Spare() ? scroll : 0U;
    }

    private void Enchant()
    {
        int tier = _wardrobe.WeaponTier;
        EnchantmentCatalog catalog = _rules.Enchantments;
        int maxLines = tier > 0
            ? (_wardrobe.KitDone ? catalog.GetMaxLines(tier) : Math.Min(2, catalog.GetMaxLines(tier)))
            : 0;
        for (int n = 0; n < MaxEnchantsPerHour && tier > 0; n++)
        {
            ItemSlot weapon = _state.Hero.Weapon;
            if (weapon.IsEmpty || weapon.Enchantments.Count >= maxLines)
            {
                return;
            }

            uint scroll = UpgradeCostModel.CheapestScroll(catalog, tier);
            if (scroll == 0U || !this.TryTakeEnchantScroll(scroll, Enchanter.GetEnchantGold(_rules, in weapon), _wardrobe.KitDone))
            {
                return;
            }

            InventoryContainer work = new(4);
            work.SetSlot(0, weapon);
            work.SetSlot(1, new ItemSlot(scroll, 1));
            _state.Tick++;
            DeterministicRandom random = Enchanter.CreateRandom(_key, _state.Tick, OwnerId, _state.Tick);
            EnchantAttempt attempt = Enchanter.TryApply(_rules, _state.Wallet, work, 0, 0U, EnchantAction.Enchant, scroll, 0, ref random, _state.Tick);
            _state.Equip(CharacterLoadout.WeaponSlot, work.GetSlot(0));
            if (!attempt.IsOk)
            {
                _state.Stock.Obtain(scroll, work.CountItem(scroll));
                return;
            }

            if (work.GetSlot(0).Enchantments.Count >= catalog.GetMaxLines(tier) && _fullEnchant[tier] == 0)
            {
                _fullEnchant[tier] = _state.Hero.Level;
            }
        }
    }

    // Takes the scroll of one enchantment only when the wallet can pay for the enchantment too: both or neither.
    // With the kit done a scroll may be bought; before that only a stocked or home-made one is used, and 600 gold stays.
    internal bool TryTakeEnchantScroll(uint scroll, long enchantGold, bool kitDone) => kitDone
        ? _workshop.TryBuy([(scroll, 1L)], _state.Hero.Level, enchantGold)
        : _workshop.TryBuyFromStock([(scroll, 1L)], spareGoldOnly: true, keepGold: enchantGold + 600L);

    // A weapon that breaks for want of repairs is gone: the best one the character can still make takes its place.
    private void Wear(double fightSeconds)
    {
        if (_bench.WearWeapon(fightSeconds))
        {
            _wardrobe.LoseWeapon();
            _wardrobe.RecoverBrokenWeapon();
        }
    }

    private void OnLevelReached()
    {
        _training.SpendPotential();
        _ledger.Close(_state.Hero.Level - 1, _state.Seconds / 3600d, _state.Wallet.Gold);
        if (_state.Hero.Level == 1 || _ladder.RequiredLevel.Contains(_state.Hero.Level))
        {
            _wardrobe.UpgradeGear();
            _wardrobe.UpgradeAccessories();
        }

        _record.BeginLevel();
    }

}
