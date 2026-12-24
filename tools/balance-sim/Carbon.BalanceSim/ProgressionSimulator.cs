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
using Carbon.Creatures.Spawning.Config;
using Carbon.Economy;
using Carbon.Economy.Config.Modeling;
using Carbon.Economy.Currency;
using Carbon.Economy.Death;
using Carbon.Economy.Enchanting;
using Carbon.Economy.Enhancement;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Items.Repair;
using Carbon.Primitives.Random;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;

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
    private static readonly ushort[] s_trackedMasterySkills =
    [
        SkillCatalog.BladeMasteryId,
        SkillCatalog.BowMasteryId,
        SkillCatalog.ArcaneFocusId,
    ];
    private const double SkillPotentialReserveShare = 0.25d;
    private const long KeepPerMaterial = 250;
    private const long SurplusCraftFloor = 90;
    private const ulong OwnerId = 1UL;
    private const ushort MiningTarget = ushort.MaxValue;

    // Surplus stockpile sinks a survival/dungeon player crafts periodically once materials exceed SurplusCraftFloor.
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
    private readonly ItemCatalogEntry[][] _accessoriesByTier;
    private readonly GameplayKey _key;
    private readonly List<SpawnTable> _landTables;
    private readonly MonsterDefinition[] _landBosses;
    private readonly BandLedger _ledger;
    private readonly CharacterState _state;
    private readonly int[] _slotTier = new int[GearLadder.Slots.Length];
    private readonly int[] _slotBest = new int[GearLadder.Slots.Length];
    private readonly int[] _accessoryTier = new int[2];
    private readonly int[] _affordable;
    private readonly int[] _firstPiece;
    private readonly int[] _complete;
    private readonly double[] _completeHours;
    private readonly int[] _skipped;
    private readonly int[] _forgeTarget;
    private readonly int[] _fullEnchant;
    private readonly double[] _veinCarry;
    private readonly double[] _realmReachHours;
    private readonly int[] _realmReachKills;
    private readonly CharacterLoadout?[] _realmSnapshots;
    private readonly int[] _realmSkillRanks;
    private readonly byte[] _skillRanks = new byte[s_trackedMasterySkills.Length];
    private readonly List<LevelRow> _levels = [];
    private readonly CharacterLoadout?[] _snapshots;
    private DeterministicRandom _random;
    private LootPityState _pity;
    private double _levelStartSeconds;
    private int _totalKills;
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
    private int _reachedRealmTier = 1;
    private ulong _skillPotentialReserve;
    private ulong _spentSkillPotential;
    private int _trainingSkillSlot = -1;
    private byte _trainingTargetRank;
    private double _trainingFinishSeconds;
    private int _skillsTrained;
    private int _highestSkillRank;
    private double _consumableCarry;
    private uint _wantedBossDrop;
    private readonly List<(ushort Index, int Level)> _farm = [];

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
        _accessoriesByTier = BuildAccessoriesByTier(_economy.Items, _ladder.TierCount);
        _key = RunKey(profile.RunKey);
        _random = new DeterministicRandom(profile.RunKey ^ 0x9E3779B97F4A7C15UL);
        _landTables = [.. content.Creatures.Spawning.SpawnTables];
        _landBosses = [.. content.Creatures.Spawning.LandBossLairs.Select(l => content.Creatures.Catalog.GetDefinition(content.Creatures.Catalog.GetIndex(l.Monster)))];
        _ledger = new BandLedger(_ladder);
        _state = new CharacterState(_combat, new Wallet(OwnerId, _economy.Config.Currencies.GoldCap, _economy.Config.Currencies.DiamondCap, _ledger));
        int tiers = _ladder.TierCount + 1;
        _affordable = new int[tiers];
        _firstPiece = new int[tiers];
        _complete = new int[tiers];
        _completeHours = new double[tiers];
        _skipped = new int[tiers];
        _forgeTarget = new int[tiers];
        _fullEnchant = new int[tiers];
        _veinCarry = new double[profile.Veins.Count];
        int realmSlots = _progression.PowerRealms.Tiers.Count + 2;
        _realmReachHours = new double[realmSlots];
        _realmReachKills = new int[realmSlots];
        _realmSnapshots = new CharacterLoadout?[realmSlots];
        _realmSkillRanks = new int[realmSlots];
        _snapshots = new CharacterLoadout?[profile.TargetLevel + 1];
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
        _realmSnapshots[1] = _state.Hero.Clone();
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

        this.UpdateSkillTraining();
        this.SpendAvailablePotential();
        this.CloseLevel();
        _ledger.Close(_state.Hero.Level, _state.Seconds / 3600d, _state.Wallet.Gold);
        PowerRealmTierConfig finalRealm = _progression.PowerRealms.Resolve(_state.Hero.Power);
        return new SimulationResult
        {
            Profile = _profile,
            Levels = _levels,
            GoldBands = _ledger.Rows,
            GearTiers = [.. Enumerable.Range(1, _ladder.TierCount).Select(t => new GearTierRow(
                t, _ladder.RequiredLevel[t], _ladder.BandEnd(t), _affordable[t], _firstPiece[t], _complete[t], _completeHours[t], _skipped[t], _forgeTarget[t], _fullEnchant[t]))],
            Snapshots = _snapshots,
            RealmReachHours = _realmReachHours,
            RealmReachKills = _realmReachKills,
            RealmSnapshots = _realmSnapshots,
            RealmSkillRanks = _realmSkillRanks,
            Stock = _state.Stock,
            TotalHours = _state.Seconds / 3600d,
            FinalPower = _state.Hero.Power,
            FinalPotential = _state.Hero.Potential + _skillPotentialReserve,
            FinalSpentPotential = _state.Hero.SpentPotential + _spentSkillPotential,
            FinalRealmTier = finalRealm.Tier,
            FinalRealmCode = finalRealm.Code,
            SkillsTrained = _skillsTrained,
            HighestSkillRank = _highestSkillRank,
            BossKills = _bossKills,
            BossAbandoned = _bossAbandoned,
            Deaths = _deaths,
            ForgeDestroys = _forgeDestroys,
        };
    }

    private static Dictionary<uint, long> ComputeItemMaterialNeeds(GameEconomy economy, uint rootItemId, long rootQty)
    {
        Dictionary<uint, long> needs = [];
        void Accumulate(uint itemId, long qty, int depth)
        {
            if (qty <= 0 || depth > 6)
            {
                return;
            }

            if (economy.Items.TryGet(itemId, out ItemCatalogEntry? entry) && entry.Category == ItemCategory.Resource && !entry.VendorBuyable)
            {
                needs[itemId] = needs.GetValueOrDefault(itemId) + qty;
            }

            foreach (Items.Crafting.CraftingRecipe recipe in economy.Recipes.All)
            {
                if (recipe.Output.ItemId != itemId)
                {
                    continue;
                }

                long crafts = (qty + recipe.Output.Quantity - 1) / recipe.Output.Quantity;
                foreach (Items.Crafting.RecipeIngredient ing in recipe.Ingredients)
                {
                    Accumulate(ing.ItemId, ing.Quantity * crafts, depth + 1);
                }

                break;
            }
        }

        Accumulate(rootItemId, rootQty, 0);
        return needs;
    }

    private static Dictionary<uint, long> ComputeKitMaterialNeeds(GameEconomy economy, GearLadder ladder, int fromTier, int toTier)
    {
        Dictionary<uint, long> needs = [];
        for (int tier = fromTier; tier <= toTier; tier++)
        {
            for (int s = 0; s < GearLadder.Slots.Length; s++)
            {
                if (ladder.Kit(tier, s) is { } piece)
                {
                    foreach ((uint itemId, long qty) in ComputeItemMaterialNeeds(economy, piece.Id, 1L))
                    {
                        needs[itemId] = needs.GetValueOrDefault(itemId) + qty;
                    }
                }
            }
        }

        return needs;
    }

    private static ItemCatalogEntry[][] BuildAccessoriesByTier(ItemCatalog items, int tierCount)
    {
        ItemCatalogEntry[] all = [.. items.All.ToArray().Where(i => i.Category == ItemCategory.Accessory)];
        ItemCatalogEntry[][] result = new ItemCatalogEntry[tierCount + 1][];
        for (int tier = 1; tier <= tierCount; tier++)
        {
            result[tier] = [.. all.Where(i => i.Tier == tier).OrderByDescending(GearLadder.StatBudget).ThenByDescending(i => i.BasePrice)];
        }

        return result;
    }

    private void KillOne()
    {
        bool isNight = _random.NextFloat() < _profile.NightShare;
        int targetKitTier = Math.Min(_ladder.TierCount, _slotBest.Min() + 1);
        bool behindOnKit = _slotBest.Min() < _ladder.TierCount &&
            _state.Hero.Level > (targetKitTier < _ladder.TierCount ? _ladder.BandEnd(targetKitTier) : _ladder.RequiredLevel[targetKitTier] + 15);
        double farmChance = behindOnKit ? Math.Max(_profile.FarmShare, 0.85d) : _profile.FarmShare;
        bool farming = _farm.Count > 0 && _random.NextFloat() < farmChance;
        (ushort Index, int Level) target = farming ? _farm[_random.NextInt(0, _farm.Count)] : default;
        if (farming && target.Index == MiningTarget)
        {
            this.Mine(target.Level);
            return;
        }

        int level = farming ? target.Level : _state.Hero.Level;
        (MonsterDefinition def, MonsterRank rank) = farming ? this.Ranked(target.Index, level, isNight) : this.PickMonster(level, isNight);
        ScaledMonsterStats monster = _combat.Monster(def, level, isNight, rank);
        double ttk = _combat.TimeToKill(_state.Hero, in _state.Stats, def, in monster);
        double ttd = _combat.TimeToDie(def, in monster, rank, in _state.Stats);
        _totalKills++;
        _levelKills++;
        _levelTtk += ttk;
        _levelTtd += Math.Min(ttd, 3600d);
        _hourDanger += double.IsPositiveInfinity(ttd) ? 0d : ttk / ttd;
        _hourKills++;
        _state.Seconds += (ttk + _profile.SecondsBetweenKills) / _profile.CombatShare;

        this.GrantKill(def, in monster, rank, isNight);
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

        ulong reserved = this.HasPendingSkillGoal() ? (ulong)Math.Floor(reward * SkillPotentialReserveShare) : 0UL;
        _skillPotentialReserve += reserved;
        _state.Hero.Potential += reward - reserved;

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
        if (realm.Tier > _reachedRealmTier)
        {
            this.UpdateSkillTraining();
            this.SpendAvailablePotential();
            for (int r = _reachedRealmTier + 1; r <= realm.Tier && r < _realmReachHours.Length; r++)
            {
                _realmReachHours[r] = _state.Seconds / 3600d;
                _realmReachKills[r] = _totalKills;
                _realmSnapshots[r] = _state.Hero.Clone();
                _realmSkillRanks[r] = _highestSkillRank;
            }

            _reachedRealmTier = realm.Tier;
        }

        int newStage = Math.Min(_profile.TargetLevel, _progression.GetEquivalentStage(_state.Hero.Power));
        while (_state.Hero.Level < newStage)
        {
            this.CloseLevel();
            _state.Hero.Level++;
            this.OnLevelReached();
        }
    }

    private bool HasPendingSkillGoal()
    {
        for (int s = 0; s < s_trackedMasterySkills.Length; s++)
        {
            byte nextRank = (byte)(_skillRanks[s] + 1);
            byte trainingTier = (byte)(s == 0 ? 1 : 2);
            if (nextRank <= 7 &&
                _progression.SkillTraining.TryGetScaled(nextRank, trainingTier, out ulong reqPower, out _, out _, out _, out _) &&
                _state.Hero.Power >= reqPower)
            {
                return true;
            }
        }

        return false;
    }

    private void UpdateSkillTraining()
    {
        if (_trainingTargetRank > 0 && _state.Seconds >= _trainingFinishSeconds)
        {
            _skillRanks[_trainingSkillSlot] = _trainingTargetRank;
            _state.Hero.Progression.SetSkillRank(s_trackedMasterySkills[_trainingSkillSlot], _trainingTargetRank);
            _highestSkillRank = Math.Max(_highestSkillRank, _trainingTargetRank);
            _skillsTrained++;
            _trainingTargetRank = 0;
            _trainingSkillSlot = -1;
            _state.RefreshStats();
        }

        if (_trainingTargetRank > 0)
        {
            return;
        }

        for (int s = 0; s < s_trackedMasterySkills.Length; s++)
        {
            byte nextRank = (byte)(_skillRanks[s] + 1);
            if (nextRank > 7)
            {
                continue;
            }

            byte trainingTier = (byte)(s == 0 ? 1 : 2);
            if (!_progression.SkillTraining.TryGetScaled(nextRank, trainingTier, out ulong reqPower, out ulong tnCost, out int durationSec, out _, out _) ||
                _state.Hero.Power < reqPower)
            {
                continue;
            }

            ulong availableTn = _skillPotentialReserve + _state.Hero.Potential;
            if (availableTn < tnCost)
            {
                continue;
            }

            ulong fromReserve = Math.Min(_skillPotentialReserve, tnCost);
            _skillPotentialReserve -= fromReserve;
            _state.Hero.Potential -= tnCost - fromReserve;
            _spentSkillPotential += tnCost;
            _trainingSkillSlot = s;
            _trainingTargetRank = nextRank;
            _trainingFinishSeconds = _state.Seconds + durationSec;
            break;
        }
    }

    private void SpendAvailablePotential()
    {
        if (!this.HasPendingSkillGoal() && _skillPotentialReserve > 0UL)
        {
            _state.Hero.Potential += _skillPotentialReserve;
            _skillPotentialReserve = 0UL;
        }

        _state.Hero.SpendPotential(_progression, _profile.AttributeSplit);
        _state.RefreshStats();
    }

    private void WearWeapon(double fightSeconds)
    {
        ItemSlot weapon = _state.Hero.Weapon;
        if (weapon.IsEmpty || !_economy.Items.TryGet(weapon.ItemId, out ItemCatalogEntry? item) || item.MaxDurability <= 0f)
        {
            return;
        }

        // ADR-081 (#281): real combat strike count from fight duration and attack speed, paired with tier-scaled per-strike wear in repair.json.
        int strikes = Math.Max(1, (int)Math.Ceiling(fightSeconds / (_profile.BaseSwingSeconds / Math.Max(1d, _state.Stats.AttackSpeedMultiplier))));
        float remainingLoss = ToolUsagePolicy.EvaluateCombatStrike(_rules, in weapon).DurabilityLoss * strikes;
        ItemArchetype arch = _rules.Items.TryGet(weapon.ItemId, out ItemArchetype? foundArch) ? foundArch : throw new InvalidOperationException();
        float max = ItemEnhancementPolicy.GetEffectiveMaxDurability(_rules, arch, ItemEnhancementPolicy.GetUpgradeLevel(in weapon));
        float repairThreshold = max * (_economy.Config.PlayerModel.RepairBelowPercent / 100f);
        ItemSlot worn = weapon;

        while (remainingLoss > 0f)
        {
            if (worn.Durability <= repairThreshold)
            {
                ItemSlot repaired = this.Repair(worn);
                if (repaired.Durability > worn.Durability)
                {
                    worn = repaired;
                }
            }

            float stepLoss = worn.Durability > repairThreshold
                ? Math.Min(remainingLoss, Math.Max(0.5f, worn.Durability - repairThreshold + 0.5f))
                : remainingLoss;
            DurabilityWearOutcome wear = DurabilityWear.Apply(_rules, in worn, stepLoss);
            remainingLoss -= stepLoss;
            worn = wear.Slot;
            if (wear.Broke)
            {
                // Repairs were unaffordable: the weapon is gone; fall back immediately to the best craftable weapon so we never fight bare-handed.
                _slotTier[0] = 0;
                _state.Equip(CharacterLoadout.WeaponSlot, ItemSlot.Empty);
                this.RecoverBrokenWeapon();
                return;
            }

            if (worn.Durability <= repairThreshold)
            {
                ItemSlot repaired = this.Repair(worn);
                if (repaired.Durability > worn.Durability)
                {
                    worn = repaired;
                }
                else if (remainingLoss > 0f)
                {
                    // Cannot pay for repair: apply all remaining wear in one final pass.
                    DurabilityWearOutcome finalWear = DurabilityWear.Apply(_rules, in worn, remainingLoss);
                    if (finalWear.Broke)
                    {
                        _slotTier[0] = 0;
                        _state.Equip(CharacterLoadout.WeaponSlot, ItemSlot.Empty);
                        this.RecoverBrokenWeapon();
                        return;
                    }

                    worn = finalWear.Slot;
                    break;
                }
            }
        }

        _state.Hero.Equipment.SetSlot(CharacterLoadout.WeaponSlot, worn);
    }

    // A full repair (repair.json, ADR-028): at the blacksmith when wallet gold covers the fee (keeping scarce materials for gear),
    // else at the player's own station with the family materials it has or can make.
    private ItemSlot Repair(ItemSlot worn)
    {
        bool smithQuoted = _rules.Repair.TryQuoteFull(in worn, RepairVenue.Blacksmith, out RepairQuote smith) == RepairError.None;
        if (smithQuoted && _state.Wallet.TrySpend(CurrencyKind.Gold, smith.GoldFee, CurrencyReason.Repair, _state.Tick).IsOk)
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

        return worn;
    }

    // Crafts one new unit into the stockpile out of spare gold and materials above the floor; a unit already held is not used.
    private bool TryCraftForStock(uint itemId, long resourceFloor)
    {
        if (!_planner.TryPlanCraft(_state.Stock, itemId, 1L, _state.Hero.Level, out CraftPlan plan) ||
            plan.VendorGold > 0 ||
            plan.Gold > this.GoldAboveRepairs() ||
            !plan.KeepsResourceFloor(_economy.Items, resourceFloor))
        {
            return false;
        }

        if (plan.FeeGold > 0)
        {
            _ = _state.Wallet.TrySpend(CurrencyKind.Gold, plan.FeeGold, CurrencyReason.CraftingFee, _state.Tick);
        }

        plan.Commit();
        return true;
    }

    // The gold left once the next repairs of the weapon are put aside.
    private long GoldAboveRepairs() => Math.Max(0L, _state.Wallet.Gold - Math.Max(this.WeaponRepairReserve() * 3L, 600L));

    // Uses stocked (or craftable from stock) non-vendor materials, optionally allowing cheap vendor herbs/fuel within goldLimit.
    private bool TryBuyFromStock(IReadOnlyList<(uint ItemId, long Quantity)> wants, bool spareGoldOnly = false, long resourceFloor = 0L, bool allowVendorHerbs = false, long keepGold = 0L)
    {
        long goldLimit = spareGoldOnly ? this.GoldAboveRepairs() : _state.Wallet.Gold;
        if (!_planner.TryPlan(_state.Stock, wants, _state.Hero.Level, out CraftPlan plan, allowVendorBuy: allowVendorHerbs) ||
            (!allowVendorHerbs && plan.VendorGold > 0) ||
            (allowVendorHerbs && plan.VendorGold > 20L) ||
            plan.Gold > goldLimit ||
            _state.Wallet.Gold - plan.Gold < keepGold)
        {
            return false;
        }

        if (resourceFloor > 0L && !plan.KeepsResourceFloor(_economy.Items, resourceFloor))
        {
            return false;
        }

        if (plan.FeeGold > 0)
        {
            _ = _state.Wallet.TrySpend(CurrencyKind.Gold, plan.FeeGold, CurrencyReason.CraftingFee, _state.Tick);
        }

        if (plan.VendorGold > 0)
        {
            _ = _state.Wallet.TrySpend(CurrencyKind.Gold, plan.VendorGold, CurrencyReason.VendorPurchase, _state.Tick);
        }

        plan.Commit();
        return true;
    }

    private void Tick(double hours)
    {
        int level = _state.Hero.Level;
        _incomePerHour = (_incomePerHour * (1d - (0.2d * hours))) + (0.2d * _ledger.LastHourFaucet());

        this.UpdateSkillTraining();
        this.SpendAvailablePotential();

        // Surface foliage and zone veins gathered during the gathering share of the interval.
        int minTierStage = _ladder.RequiredLevel[Math.Clamp(_slotTier.Min(), 1, _ladder.TierCount)];
        int eligibleVeins = 0;
        for (int v = 0; v < _profile.Veins.Count; v++)
        {
            VeinRate vein = _profile.Veins[v];
            if (vein.MinLevel <= level + ReachStages && (v < 2 || vein.MinLevel >= minTierStage || _state.Stock.Count(_economy.Items.ResolveId(vein.Ore)) < KeepPerMaterial))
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
                if (vein.MinLevel <= level + ReachStages && (v < 2 || vein.MinLevel >= minTierStage || _state.Stock.Count(itemId) < KeepPerMaterial))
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
        this.SellSurplus();
        _farm.Clear();
        _wantedBossDrop = 0U;
        this.StockpileExpiringKitMaterials();
        this.PreCraftTargetKitReagents();
        this.UpgradeGear();
        this.UpgradeAccessories();
        this.Forge();
        this.Enchant();
        this.CraftStockpileSupplies(level, hours);
        this.SellSurplus();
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
        long floor = _slotBest.Min() >= _ladder.TierCount ? 10L : SurplusCraftFloor;

        // Transmute surplus forge_ward_scroll drops into blessed_forge_scroll with a low floor on the scroll itself.
        if (_economy.Items.TryGetByCode("blessed_forge_scroll", out ItemCatalogEntry? blessedScroll))
        {
            for (int n = 0; n < 12 && _state.Stock.Count(blessedScroll.Id) < 32; n++)
            {
                if (!this.TryCraftForStock(blessedScroll.Id, resourceFloor: 5L))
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
                if (!this.TryCraftForStock(scroll.Id, floor))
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
                if (!this.TryBuyFromStock([(item.Id, 1L)], spareGoldOnly: true, resourceFloor: floor, allowVendorHerbs: allowHerbs))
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
                _economy.Prices.GetBuyPrice(item.Id, stageLevel) * use.PerHour <= this.Spare())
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
            this.WearWeapon(ttk);
        }
    }

    private MonsterDefinition PickBoss(int level)
    {
        if (_wantedBossDrop != 0U)
        {
            foreach (MonsterDefinition candidate in _landBosses)
            {
                if (_economy.Loot.TryGet(candidate.LootTableId, out LootTable? table) && Drops(table, _wantedBossDrop, level))
                {
                    return candidate;
                }
            }
        }

        return _landBosses[_random.NextInt(0, _landBosses.Length)];
    }

    private void RecoverBrokenWeapon()
    {
        bool prefersPhysical = _profile.AttributeSplit.Count < 4 || _profile.AttributeSplit[2] >= _profile.AttributeSplit[3];
        for (int tier = Math.Max(1, _slotBest[0]); tier >= 1; tier--)
        {
            IReadOnlyList<ItemCatalogEntry> candidates = _ladder.Candidates(tier, 0);
            if (prefersPhysical)
            {
                candidates = [.. candidates.OrderByDescending(c => (c.Capabilities & ToolCapabilities.MagicFocus) == 0)];
            }

            foreach (ItemCatalogEntry weapon in candidates)
            {
                if (this.TryBuy([(weapon.Id, 1L)], _state.Hero.Level, 0L, farmMissing: false))
                {
                    _slotTier[0] = tier;
                    _slotBest[0] = Math.Max(_slotBest[0], tier);
                    _state.Equip(CharacterLoadout.WeaponSlot, new ItemSlot(weapon.Id, 1, _state.NextInstance(), weapon.MaxDurability));
                    return;
                }
            }
        }
    }

    // Stockpiles materials for upcoming gear kits from low-cap biome monsters while the character is still inside their
    // no-penalty drop window (matching GearGrindModel's assumption that low-tier biome materials are banked on the way up).
    private void StockpileExpiringKitMaterials()
    {
        int currentKitTier = _slotBest.Min();
        if (currentKitTier < 1 || currentKitTier >= _ladder.TierCount)
        {
            return;
        }

        // Look ahead to upcoming gear tiers while low-cap biome monsters are still inside their no-penalty stage window.
        int maxLookaheadTier = Math.Min(_ladder.TierCount, currentKitTier + 4);
        Dictionary<uint, long> upcomingNeeds = ComputeKitMaterialNeeds(_economy, _ladder, currentKitTier + 1, maxLookaheadTier);
        int grace = _economy.Config.ItemDropLevelPenalty.GraceGap;
        foreach ((uint itemId, long needed) in upcomingNeeds)
        {
            if (_state.Stock.Count(itemId) >= Math.Min(KeepPerMaterial, needed))
            {
                continue;
            }

            if (this.FarmSource(itemId) is { } source &&
                source.Index != MiningTarget &&
                source.Level >= _state.Hero.Level - grace &&
                source.Level <= _state.Hero.Level + ReachStages)
            {
                MonsterDefinition def = _content.Creatures.Catalog.GetDefinition(source.Index);
                if (def.MaxLevel < 100 && def.MaxLevel <= _state.Hero.Level + 18 && !_farm.Contains(source))
                {
                    _farm.Add(source);
                }
            }
        }
    }

    // Incrementally refines and smelts craftable sub-ingredients (ingots, stone_core, ash_essence, hides, toxins)
    // one unit at a time into the stockpile for the active target kit tier so high-quantity pieces (e.g. chitin_cuirass)
    // never require holding 900+ raw reagents in a single atomic transaction.
    private void PreCraftTargetKitReagents()
    {
        bool prefersPhysical = _profile.AttributeSplit.Count < 4 || _profile.AttributeSplit[2] >= _profile.AttributeSplit[3];
        int targetKitTier = Math.Min(_ladder.TierCount, _slotBest.Min() + 1);
        long safeRepairGold = this.WeaponRepairReserve() * 2L;
        for (int s = 0; s < GearLadder.Slots.Length; s++)
        {
            int nextTier = _slotTier[s] == 0
                ? Math.Max(1, Math.Min(targetKitTier, _slotBest[s]))
                : _slotTier[s] + 1;
            if (nextTier > targetKitTier || _slotTier[s] >= targetKitTier)
            {
                continue;
            }

            IReadOnlyList<ItemCatalogEntry> candidates = _ladder.Candidates(nextTier, s);
            if (s == 0 && prefersPhysical)
            {
                candidates = [.. candidates.OrderByDescending(c => (c.Capabilities & ToolCapabilities.MagicFocus) == 0)];
            }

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
                        this.QueueMissingMaterial(ing.ItemId);
                    }

                    continue;
                }

                int safety = 0;
                while (_state.Stock.Count(ing.ItemId) < ing.Quantity && safety++ < 64)
                {
                    if (!_planner.TryPlanCraft(_state.Stock, ing.ItemId, 1L, _state.Hero.Level, out CraftPlan plan, allowVendorBuy: false, scoreSource: this.ScoreMaterialSource) ||
                        plan.VendorGold > 50L ||
                        _state.Wallet.Gold - plan.Gold < safeRepairGold)
                    {
                        if (plan.Missing != 0U)
                        {
                            this.QueueMissingMaterial(plan.Missing);
                        }

                        break;
                    }

                    if (plan.FeeGold > 0)
                    {
                        _ = _state.Wallet.TrySpend(CurrencyKind.Gold, plan.FeeGold, CurrencyReason.CraftingFee, _state.Tick);
                    }

                    if (plan.VendorGold > 0)
                    {
                        _ = _state.Wallet.TrySpend(CurrencyKind.Gold, plan.VendorGold, CurrencyReason.VendorPurchase, _state.Tick);
                    }

                    plan.Commit();
                }
            }
        }
    }

    private void QueueAllMissingItemMaterials(uint targetItemId)
    {
        foreach ((uint matId, long needed) in ComputeItemMaterialNeeds(_economy, targetItemId, 1L))
        {
            if (_state.Stock.Count(matId) < needed && !_planner.TryPlan(_state.Stock, [(matId, needed)], _state.Hero.Level, out _, allowVendorBuy: false))
            {
                this.QueueMissingMaterial(matId);
            }
        }
    }

    private void UpgradeGear()
    {
        int level = _state.Hero.Level;
        bool changed = false;
        bool prefersPhysical = _profile.AttributeSplit.Count < 4 || _profile.AttributeSplit[2] >= _profile.AttributeSplit[3];
        if (_slotTier[0] == 0 && _slotBest[0] > 0)
        {
            this.RecoverBrokenWeapon();
        }

        this.RecordAffordableKits();
        int targetKitTier = Math.Min(_ladder.TierCount, _slotBest.Min() + 1);
        for (int s = 0; s < GearLadder.Slots.Length; s++)
        {
            // ADR-080 retired level locks: the player wears the highest tier it can pay for now. It farms only for the next
            // piece of the lowest kit (1 -> 2 -> ... -> 6), and recovers a broken weapon at once.
            int nextTier = _slotTier[s] == 0
                ? Math.Max(1, Math.Min(targetKitTier, _slotBest[s]))
                : _slotTier[s] + 1;
            for (int tier = _ladder.TierCount; tier >= nextTier; tier--)
            {
                if (this.TryWear(s, tier, farm: tier == nextTier && nextTier <= targetKitTier, prefersPhysical))
                {
                    changed = true;
                    break;
                }
            }
        }

        if (!changed)
        {
            return;
        }

        int worst = _slotBest.Min();
        for (int tier = 1; tier <= worst; tier++)
        {
            if (_complete[tier] == 0)
            {
                _complete[tier] = level;
                _completeHours[tier] = _state.Seconds / 3600d;
            }
        }
    }

    // Buys or crafts the first piece of a tier the character can pay for now and wears it. A tier passed on the way to it
    // that was never worn counts as skipped. When farming, the missing materials of the best piece are queued.
    private bool TryWear(int slotIndex, int tier, bool farm, bool prefersPhysical)
    {
        IReadOnlyList<ItemCatalogEntry> candidates = _ladder.Candidates(tier, slotIndex);
        if (slotIndex == 0 && prefersPhysical)
        {
            // A higher focus is no upgrade for a build that fights with steel or bow.
            candidates = [.. candidates.Where(c => (c.Capabilities & ToolCapabilities.MagicFocus) == 0)];
        }

        int level = _state.Hero.Level;
        bool wanted = false;
        foreach (ItemCatalogEntry item in candidates)
        {
            // Keep enough gold to repair the active weapon unless we are replacing the weapon itself.
            long repairCushion = slotIndex == 0 ? 0L : this.WeaponRepairReserve();
            if (!this.TryBuy([(item.Id, 1L)], level, repairCushion, farmMissing: farm && !wanted, keepReserve: farm))
            {
                if (farm && !wanted)
                {
                    this.QueueAllMissingItemMaterials(item.Id);
                }

                wanted = true;
                continue;
            }

            for (int skipped = _slotBest[slotIndex] + 1; skipped < tier; skipped++)
            {
                _skipped[skipped]++;
            }

            _slotTier[slotIndex] = tier;
            _slotBest[slotIndex] = Math.Max(_slotBest[slotIndex], tier);
            _state.Equip(CharacterLoadout.SlotOf(GearLadder.Slots[slotIndex]), new ItemSlot(item.Id, 1, _state.NextInstance(), item.MaxDurability));
            if (_firstPiece[tier] == 0)
            {
                _firstPiece[tier] = level;
            }

            return true;
        }

        return false;
    }

    // The first stage at which the wallet and the stock could pay the whole kit at once.
    private void RecordAffordableKits()
    {
        for (int tier = 1; tier <= _ladder.TierCount; tier++)
        {
            if (_affordable[tier] != 0)
            {
                continue;
            }

            List<(uint, long)> kit = [];
            for (int s = 0; s < GearLadder.Slots.Length; s++)
            {
                if (_ladder.Kit(tier, s) is { } piece)
                {
                    kit.Add((piece.Id, 1L));
                }
            }

            if (_planner.TryPlan(_state.Stock, kit, _state.Hero.Level, out CraftPlan plan) && plan.Gold <= _state.Wallet.Gold)
            {
                _affordable[tier] = _state.Hero.Level;
            }
        }
    }

    private void UpgradeAccessories()
    {
        int[] slots = [PlayerInventoryLayout.Accessory1Slot, PlayerInventoryLayout.Accessory2Slot];
        for (int a = 0; a < slots.Length; a++)
        {
            for (int tier = _accessoryTier[a] + 1; tier <= _ladder.TierCount; tier++)
            {
                bool equipped = false;
                foreach (ItemCatalogEntry item in _accessoriesByTier[tier])
                {
                    // Craft accessories from stocked drops & gold ingots without diverting weapon/armour farming.
                    if (!this.TryBuyFromStock([(item.Id, 1L)], spareGoldOnly: true, resourceFloor: _slotTier.Min() >= _ladder.TierCount ? 0L : SurplusCraftFloor))
                    {
                        continue;
                    }

                    _accessoryTier[a] = tier;
                    _state.Equip(slots[a], new ItemSlot(item.Id, 1, _state.NextInstance(), item.MaxDurability));
                    equipped = true;
                    break;
                }

                if (!equipped)
                {
                    break;
                }
            }
        }
    }

    // Forging and enchanting proceed once the character has completed the full 5-piece kit of its best reached weapon tier.
    private bool KitDone => _slotTier[0] > 0 && _slotTier[0] >= _slotBest[0] && _slotTier.Min() >= _slotTier[0];

    private void Forge()
    {
        int tier = _slotTier[0];
        int targetUpgrade = this.KitDone ? _profile.ForgeTarget : Math.Min(5, _profile.ForgeTarget);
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

            if (!this.TryBuy(wants, _state.Hero.Level, step.Gold, farmMissing: _slotTier[0] == _ladder.TierCount))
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
                _slotTier[0] = 0;
                _state.Equip(CharacterLoadout.WeaponSlot, ItemSlot.Empty);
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
        return scroll != 0U && _planner.TryPlan(_state.Stock, [(scroll, 1L)], _state.Hero.Level, out CraftPlan plan) && plan.Gold <= this.Spare() ? scroll : 0U;
    }

    private void Enchant()
    {
        int tier = _slotTier[0];
        EnchantmentCatalog catalog = _rules.Enchantments;
        int maxLines = tier > 0
            ? (this.KitDone ? catalog.GetMaxLines(tier) : Math.Min(2, catalog.GetMaxLines(tier)))
            : 0;
        for (int n = 0; n < MaxEnchantsPerHour && tier > 0; n++)
        {
            ItemSlot weapon = _state.Hero.Weapon;
            if (weapon.IsEmpty || weapon.Enchantments.Count >= maxLines)
            {
                return;
            }

            uint scroll = UpgradeCostModel.CheapestScroll(catalog, tier);
            if (scroll == 0U || !this.TryTakeEnchantScroll(scroll, Enchanter.GetEnchantGold(_rules, in weapon), this.KitDone))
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
        ? this.TryBuy([(scroll, 1L)], _state.Hero.Level, enchantGold)
        : this.TryBuyFromStock([(scroll, 1L)], spareGoldOnly: true, keepGold: enchantGold + 600L);

    // Plans the items and, when the wallet covers the plan plus `extraGold` and keeps the reserve for upgrades, pays
    // the fees and vendor gold and hands the items over (taken from the stockpile, crafted or bought). Gear itself is
    // not held back by the reserve.
    private bool TryBuy(IReadOnlyList<(uint ItemId, long Quantity)> wants, int level, long extraGold, bool farmMissing = false, bool keepReserve = true)
    {
        if (!_planner.TryPlan(_state.Stock, wants, level, out CraftPlan plan, allowVendorBuy: true, scoreSource: this.ScoreMaterialSource))
        {
            if (farmMissing && plan.Missing != 0U)
            {
                this.QueueMissingMaterial(plan.Missing);
            }

            return false;
        }

        long budget = _state.Wallet.Gold - extraGold;
        if (keepReserve && extraGold > 0 && !farmMissing && plan.Gold + extraGold > this.Spare())
        {
            return false;
        }

        if (plan.Gold > budget)
        {
            // When vendor markup makes the plan unaffordable, find the underlying farmable drop or vein instead.
            if (farmMissing &&
                !_planner.TryPlan(_state.Stock, wants, level, out CraftPlan farmPlan, allowVendorBuy: false, scoreSource: this.ScoreMaterialSource) &&
                farmPlan.Missing != 0U)
            {
                this.QueueMissingMaterial(farmPlan.Missing);
            }

            return false;
        }

        if (plan.FeeGold > 0)
        {
            _ = _state.Wallet.TrySpend(CurrencyKind.Gold, plan.FeeGold, CurrencyReason.CraftingFee, _state.Tick);
        }

        if (plan.VendorGold > 0)
        {
            _ = _state.Wallet.TrySpend(CurrencyKind.Gold, plan.VendorGold, CurrencyReason.VendorPurchase, _state.Tick);
        }

        plan.Commit();
        return true;
    }

    private int ScoreMaterialSource(uint itemId)
    {
        if (this.FarmSource(itemId) is { } source)
        {
            return source.Index == MiningTarget ? 10_000 : 1_000 - Math.Max(0, _state.Hero.Level - source.Level);
        }

        foreach (MonsterDefinition boss in _landBosses)
        {
            if (_economy.Loot.TryGet(boss.LootTableId, out LootTable? table) && Drops(table, itemId, _state.Hero.Level))
            {
                return 500;
            }
        }

        return -1;
    }

    private void QueueMissingMaterial(uint itemId)
    {
        if (this.FarmSource(itemId) is { } source)
        {
            if (!_farm.Contains(source))
            {
                _farm.Add(source);
            }
        }
        else if (_wantedBossDrop == 0U)
        {
            _wantedBossDrop = itemId;
        }
    }

    // Where to farm a missing material: its veins when it is a reachable vein ore, else the land monster species whose
    // loot table drops it at the highest reachable stage (within _state.Hero.Level + ReachStages).
    private (ushort Index, int Level)? FarmSource(uint itemId)
    {
        int maxReach = _state.Hero.Level + ReachStages;
        for (int v = 0; v < _profile.Veins.Count; v++)
        {
            if (_profile.Veins[v].MinLevel <= maxReach && _economy.Items.ResolveId(_profile.Veins[v].Ore) == itemId)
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

                    int maxMonsterLevel = def.MaxLevel >= 100 ? maxReach : def.MaxLevel;
                    int maxTableLevel = table.MaxLevel >= 100 ? maxReach : table.MaxLevel;
                    int top = Math.Min(maxReach, Math.Min(maxMonsterLevel, maxTableLevel));
                    for (int level = top; level >= Math.Max(def.MinLevel, table.MinLevel); level--)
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

    private long WeaponRepairReserve()
    {
        ItemSlot weapon = _state.Hero.Weapon;
        if (weapon.IsEmpty || !_rules.Items.TryGet(weapon.ItemId, out ItemArchetype? arch))
        {
            return 0L;
        }

        float max = ItemEnhancementPolicy.GetEffectiveMaxDurability(_rules, arch, ItemEnhancementPolicy.GetUpgradeLevel(in weapon));
        ItemSlot damagedProbe = weapon with { Durability = MathF.Max(1f, max * 0.25f) };
        return _rules.Repair.TryQuoteFull(in damagedProbe, RepairVenue.Blacksmith, out RepairQuote quote) == RepairError.None
            ? quote.GoldFee * 2L
            : 0L;
    }

    private long Spare() => Math.Max(0L, _state.Wallet.Gold - Math.Max(this.WeaponRepairReserve(), (long)(_incomePerHour * _profile.ReserveHours)));

    private void SellSurplus()
    {
        foreach ((uint id, long count) in _state.Stock.Held())
        {
            if (!_economy.Items.TryGet(id, out ItemCatalogEntry? item))
            {
                continue;
            }

            long keep = item.Category == ItemCategory.Resource ? KeepPerMaterial : (item.Tags.Contains("enchanting") || item.Code == "blessed_forge_scroll") ? 40L : 0L;
            long sell = count - keep;
            long price = _economy.Prices.GetSellPrice(id);
            if (sell <= 0 || price <= 0)
            {
                continue;
            }

            _state.Stock.Sell(id, sell);
            _ = _state.Wallet.TryCredit(CurrencyKind.Gold, sell * price, CurrencyReason.VendorSale, _state.Tick);
        }
    }

    private void OnLevelReached()
    {
        this.SpendAvailablePotential();
        _ledger.Close(_state.Hero.Level - 1, _state.Seconds / 3600d, _state.Wallet.Gold);
        if (_state.Hero.Level == 1 || _ladder.RequiredLevel.Contains(_state.Hero.Level))
        {
            this.UpgradeGear();
            this.UpgradeAccessories();
        }

        _levelStartSeconds = _state.Seconds;
        _levelKills = 0;
        _levelTtk = 0d;
        _levelTtd = 0d;
        _snapshots[_state.Hero.Level] = _state.Hero.Clone();
    }

    private void CloseLevel()
    {
        string gear = string.Join('/', _slotTier.Select(t => t.ToString(CultureInfo.InvariantCulture)));
        ItemSlot weapon = _state.Hero.Weapon;
        _snapshots[_state.Hero.Level] = _state.Hero.Clone();
        int realmTier = _progression.PowerRealms.ResolveTier(_state.Hero.Power);
        _levels.Add(new LevelRow(
            _state.Hero.Level,
            _state.Hero.Power,
            realmTier,
            _levelStartSeconds / 3600d,
            (_state.Seconds - _levelStartSeconds) / 3600d,
            _levelKills,
            _levelKills == 0 ? 0d : _levelTtk / _levelKills,
            _levelKills == 0 ? 0d : _levelTtd / _levelKills,
            _state.Wallet.Gold,
            gear,
            ItemEnhancementPolicy.GetUpgradeLevel(in weapon),
            weapon.Enchantments.Count));
    }
}
