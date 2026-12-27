// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;

namespace Carbon.BalanceSim;

/// <summary>Everything one simulated ADR-080 run measured across stages and Dark Fantasy Power Realms.</summary>
internal sealed record SimulationResult
{
    /// <summary>Gets the profile that ran.</summary>
    public required BalanceProfile Profile { get; init; }

    /// <summary>Gets one row per equivalent monster stage reached.</summary>
    public required IReadOnlyList<LevelRow> Levels { get; init; }

    /// <summary>Gets gold faucets and sinks per gear-tier stage band.</summary>
    public required IReadOnlyList<GoldBandRow> GoldBands { get; init; }

    /// <summary>Gets when each gear tier was first worn and complete.</summary>
    public required IReadOnlyList<GearTierRow> GearTiers { get; init; }

    /// <summary>Gets the character snapshot at each equivalent stage (index = stage).</summary>
    public required IReadOnlyList<CharacterLoadout?> Snapshots { get; init; }

    /// <summary>Gets play hours when each Power Realm tier (index = tier 1..12) was reached during the run (0 = beyond run).</summary>
    public required IReadOnlyList<double> RealmReachHours { get; init; }

    /// <summary>Gets cumulative kills when each Power Realm tier (index = tier 1..12) was reached during the run.</summary>
    public required IReadOnlyList<int> RealmReachKills { get; init; }

    /// <summary>Gets the character snapshot captured on breaking through each Power Realm tier (index = tier 1..12).</summary>
    public required IReadOnlyList<CharacterLoadout?> RealmSnapshots { get; init; }

    /// <summary>Gets the highest timed skill rank reached on breaking through each Power Realm tier (index = tier 1..12).</summary>
    public required IReadOnlyList<int> RealmSkillRanks { get; init; }

    /// <summary>Gets the lifetime material counters.</summary>
    public required Stockpile Stock { get; init; }

    /// <summary>
    /// Gets the play hours each hour of hunting came with in the last band: the trips to the tower, the world boss and the
    /// maps, which a player above the run goes on making.
    /// </summary>
    public double HoursPerHuntingHour => this.GoldBands.LastOrDefault(b => b.HuntingPlayHours > 0d) is { } band
        ? band.Hours / band.HuntingPlayHours
        : 1d;

    /// <summary>Gets the total play hours.</summary>
    public required double TotalHours { get; init; }

    /// <summary>Gets the final combat Power (SM).</summary>
    public required ulong FinalPower { get; init; }

    /// <summary>Gets the final unspent Potential (TN).</summary>
    public required ulong FinalPotential { get; init; }

    /// <summary>Gets the cumulative Potential (TN) spent on direct attributes and skill training.</summary>
    public required ulong FinalSpentPotential { get; init; }

    /// <summary>Gets the current Dark Fantasy Power Realm tier at the end of the run (1..12).</summary>
    public required int FinalRealmTier { get; init; }

    /// <summary>Gets the current Dark Fantasy Power Realm code at the end of the run.</summary>
    public required string FinalRealmCode { get; init; }

    /// <summary>Gets the number of timed skill ranks completed at the Skill Master NPC.</summary>
    public required int SkillsTrained { get; init; }

    /// <summary>Gets the highest timed skill rank reached (0..7).</summary>
    public required int HighestSkillRank { get; init; }

    /// <summary>Gets the boss kills.</summary>
    public required int BossKills { get; init; }

    /// <summary>Gets the boss attempts abandoned (too slow or too deadly).</summary>
    public required int BossAbandoned { get; init; }

    /// <summary>Gets the deaths.</summary>
    public required int Deaths { get; init; }

    /// <summary>Gets the weapons destroyed at the forge.</summary>
    public required int ForgeDestroys { get; init; }
}
