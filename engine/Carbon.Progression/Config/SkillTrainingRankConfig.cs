// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Progression.Config;

/// <summary>
/// Base training requirements for one skill rank transition (e.g. Rank 0->1, ..., Rank 6->7; ADR-080).
/// Multiplied by the skill's <see cref="SkillTrainingConfig.TierMultipliers"/> entry.
/// </summary>
public sealed class SkillTrainingRankConfig
{
    /// <summary>Target rank (<c>1..7</c>).</summary>
    [JsonInclude]
    public byte TargetRank { get; internal set; } = 1;

    /// <summary>Base minimum Power (SM) required to learn or upgrade to <see cref="TargetRank"/>.</summary>
    public ulong RequiredPower { get; init; }

    /// <summary>Base Potential (TN) spent to start timed training at the Skill Master NPC.</summary>
    public ulong PotentialCost { get; init; }

    /// <summary>Base timed training duration in seconds.</summary>
    public int DurationSeconds { get; init; }

    /// <summary>Maximum Diamonds to skip the full training duration immediately.</summary>
    public int MaxSkipDiamonds { get; init; }

    /// <summary>Number of matching skill scrolls required to advance instantly without waiting.</summary>
    [JsonInclude]
    public int ScrollCount { get; internal set; } = 1;
}
