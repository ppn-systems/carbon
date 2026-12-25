// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning.Config;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Economy.Death;
using Carbon.Economy.Loot;
using Carbon.Primitives.Random;

namespace Carbon.BalanceSim;

/// <summary>
/// The character's hunting: which monster or boss it fights, how long and how dangerous the fight is, and its deaths.
/// </summary>
internal sealed class Hunting(
    BalanceContent content,
    BalanceProfile profile,
    CombatModel combat,
    GearLadder ladder,
    CharacterState state,
    RunRecord record,
    FarmPlan farmPlan,
    Gathering gathering,
    Spoils spoils)
{
    private readonly GameEconomy _economy = content.Economy;
    private readonly List<SpawnTable> _landTables = [.. content.Creatures.Spawning.SpawnTables];
    private DeterministicRandom _random = new(profile.RunKey ^ 0x9E3779B97F4A7C15UL);
    private double _hourDanger;
    private int _hourKills;
    private double _deathCarry;
    private double _bossCarry;

    /// <summary>Gets the bosses killed.</summary>
    public int BossKills { get; private set; }

    /// <summary>Gets the boss fights given up.</summary>
    public int BossAbandoned { get; private set; }

    /// <summary>Gets the deaths.</summary>
    public int Deaths { get; private set; }

    /// <summary>Fights one monster, or spends a minute at a vein it needs.</summary>
    /// <param name="lowestBestTier">Lowest of the best gear tiers the slots reached.</param>
    /// <param name="afterFight">What follows a kill, given the seconds it took.</param>
    public void HuntOne(int lowestBestTier, Action<double> afterFight)
    {
        bool isNight = _random.NextFloat() < profile.NightShare;
        int targetKitTier = Math.Min(ladder.TierCount, lowestBestTier + 1);
        bool behindOnKit = lowestBestTier < ladder.TierCount &&
            state.Hero.Level > (targetKitTier < ladder.TierCount ? ladder.BandEnd(targetKitTier) : ladder.RequiredLevel[targetKitTier] + 15);
        double farmChance = behindOnKit ? Math.Max(profile.FarmShare, 0.85d) : profile.FarmShare;
        bool farming = farmPlan.Targets.Count > 0 && _random.NextFloat() < farmChance;
        (ushort Index, int Level) target = farming ? farmPlan.Targets[_random.NextInt(0, farmPlan.Targets.Count)] : default;
        if (farming && target.Index == FarmPlan.MiningTarget)
        {
            gathering.MineForAMinute(target.Level);
            return;
        }

        int level = farming ? target.Level : state.Hero.Level;
        (MonsterDefinition def, MonsterRank rank) = farming ? this.Ranked(target.Index, level, isNight) : this.PickMonster(level, isNight);
        ScaledMonsterStats monster = combat.Monster(def, level, isNight, rank);
        double ttk = combat.TimeToKill(state.Hero, in state.Stats, def, in monster);
        double ttd = combat.TimeToDie(def, in monster, rank, in state.Stats);
        record.CountKill(ttk, ttd);
        _hourDanger += double.IsPositiveInfinity(ttd) ? 0d : ttk / ttd;
        _hourKills++;
        state.Seconds += (ttk + profile.SecondsBetweenKills) / profile.CombatShare;

        spoils.Take(def, in monster, rank, isNight);
        afterFight(ttk);
    }

    /// <summary>Charges the deaths of an interval: they scale with the danger of the fights since the last one.</summary>
    /// <param name="level">Current level.</param>
    /// <param name="hours">Length of the interval.</param>
    public void Die(int level, double hours)
    {
        // Deaths scale with danger: the share of its health the character loses per fight against the reference half.
        double danger = _hourKills == 0 ? 0d : _hourDanger / _hourKills;
        _deathCarry += profile.BaseDeathsPerHour * hours * Math.Clamp(danger / 0.5d, 0.25d, 3d);
        int clampedLevel = Math.Clamp(level, 1, _economy.Config.MaxLevel);
        while (_deathCarry >= 1d)
        {
            _deathCarry -= 1d;
            this.Deaths++;
            long loss = DeathGoldPenalty.ComputeLoss(_economy.Config.DeathPenalty, state.Wallet.Gold, clampedLevel);
            _ = state.Wallet.TrySpend(CurrencyKind.Gold, loss, CurrencyReason.DeathDrop, state.Tick);
            state.Seconds += profile.DeathDowntimeSeconds;
        }
    }

    /// <summary>Tries the boss lairs of an interval.</summary>
    /// <param name="level">Current level.</param>
    /// <param name="hours">Length of the interval.</param>
    /// <param name="afterFight">What follows a kill, given the seconds it took.</param>
    public void FightBosses(int level, double hours, Action<double> afterFight)
    {
        _bossCarry += profile.BossAttemptsPerHour * hours;
        while (_bossCarry >= 1d && farmPlan.LandBosses.Count > 0)
        {
            _bossCarry -= 1d;
            MonsterDefinition boss = this.PickBoss(level);
            ScaledMonsterStats stats = combat.Monster(boss, level, isNight: false, MonsterRank.Boss);
            int party = Math.Max(1, profile.BossPartySize);
            double ttk = combat.TimeToKill(state.Hero, in state.Stats, boss, in stats) / party;
            double ttd = combat.TimeToDie(boss, in stats, MonsterRank.Boss, in state.Stats) * party;
            if (ttk > profile.MaxBossFightSeconds || ttd <= ttk)
            {
                this.BossAbandoned++;
                state.Seconds += 120d;
                continue;
            }

            this.BossKills++;
            state.Seconds += ttk + 120d;
            spoils.Take(boss, in stats, MonsterRank.Boss, isNight: false, partyDivisor: party);
            afterFight(ttk);
        }
    }

    /// <summary>Starts counting the danger of the next interval.</summary>
    public void BeginInterval()
    {
        _hourKills = 0;
        _hourDanger = 0d;
    }

    private static bool Eligible(MonsterCatalog catalog, SpawnTableEntry entry, int level) =>
        catalog.TryGetIndex(entry.Monster, out ushort index) && catalog.GetDefinition(index).IsSpawnableAt(level);

    private static float Weight(SpawnTableEntry entry, bool isNight) => isNight ? entry.NightWeight ?? entry.Weight : entry.Weight;

    private MonsterDefinition PickBoss(int level)
    {
        if (farmPlan.WantedBossDrop != 0U)
        {
            foreach (MonsterDefinition candidate in farmPlan.LandBosses)
            {
                if (_economy.Loot.TryGet(candidate.LootTableId, out LootTable? table) && FarmPlan.Drops(table, farmPlan.WantedBossDrop, level))
                {
                    return candidate;
                }
            }
        }

        return farmPlan.LandBosses[_random.NextInt(0, farmPlan.LandBosses.Count)];
    }

    private (MonsterDefinition Def, MonsterRank Rank) PickMonster(int level, bool isNight)
    {
        MonsterCatalog catalog = content.Creatures.Catalog;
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
        MonsterCatalog catalog = content.Creatures.Catalog;
        SpawningConfig spawning = content.Creatures.Spawning;
        float eliteChance = isNight ? spawning.Night.EliteChance : spawning.DayEliteChance;
        if (_random.NextFloat() < eliteChance && catalog.TryGetEliteVariant(index, out ushort eliteIndex) && catalog.GetDefinition(eliteIndex).IsSpawnableAt(level))
        {
            index = eliteIndex;
        }

        MonsterDefinition def = catalog.GetDefinition(index);
        MonsterRank rank = MonsterRankPolicy.RollRank(content.Creatures.Spawning.Ranks, def.IsBoss, def.IsElite, combat.DistanceFor(level), isNight, _random.NextFloat());
        return (def, rank);
    }
}
