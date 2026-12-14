// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items;

/// <summary>
/// Immutable specification of a daily bounty rank's count range, framed gold range, and fixed bonus rewards (ADR-077).
/// </summary>
/// <param name="Tier">Bounty rank tier.</param>
/// <param name="ObjectiveKind">Contract objective category.</param>
/// <param name="MinCount">Minimum randomized kill count.</param>
/// <param name="MaxCount">Maximum randomized kill count.</param>
/// <param name="MinGold">Minimum randomized gold payout shown in the gold range frame.</param>
/// <param name="MaxGold">Maximum randomized gold payout shown in the gold range frame.</param>
/// <param name="RewardPotential">Power and Potential points granted on claim (ADR-080).</param>
/// <param name="RewardDiamonds">Diamonds granted on claim (ADR-080).</param>
public readonly record struct BountyTierSpec(
    BountyTier Tier,
    BountyObjectiveKind ObjectiveKind,
    ushort MinCount,
    ushort MaxCount,
    int MinGold,
    int MaxGold,
    ulong RewardPotential,
    int RewardDiamonds);
