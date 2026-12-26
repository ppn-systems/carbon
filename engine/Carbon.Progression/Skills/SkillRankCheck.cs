// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Skills;

/// <summary>The answer of <see cref="SkillRankRequirement"/>, with what the next rank asks of each way to it.</summary>
/// <param name="Verdict">Whether the rank is open.</param>
/// <param name="NextRank">The rank asked about; 0 when there is none.</param>
/// <param name="RequiredPower">Power the rank asks for.</param>
/// <param name="PotentialCost">Potential that training it costs.</param>
/// <param name="DurationSeconds">How long training it takes.</param>
/// <param name="ScrollCount">Scrolls that learning it takes.</param>
public readonly record struct SkillRankCheck(
    SkillRankVerdict Verdict,
    byte NextRank = 0,
    ulong RequiredPower = 0UL,
    ulong PotentialCost = 0UL,
    int DurationSeconds = 0,
    int ScrollCount = 0);
