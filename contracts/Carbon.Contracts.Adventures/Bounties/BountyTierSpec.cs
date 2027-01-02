// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures.Bounties;

/// <summary>
/// Immutable specification of a daily bounty rank's count range and mystery rewards: Gold always, and by luck Diamonds, Lucky Spin Tickets and
/// time off a skill in training (ADR-077, ADR-224).
/// </summary>
/// <param name="Tier">Bounty rank tier.</param>
/// <param name="ObjectiveKind">Contract objective category.</param>
/// <param name="MinCount">Minimum randomized kill count.</param>
/// <param name="MaxCount">Maximum randomized kill count.</param>
/// <param name="MinGold">Minimum randomized gold payout.</param>
/// <param name="MaxGold">Maximum randomized gold payout.</param>
/// <param name="MinDiamonds">Minimum randomized diamond payout.</param>
/// <param name="MaxDiamonds">Maximum randomized diamond payout.</param>
/// <param name="MinTickets">Minimum randomized Lucky Spin Ticket payout.</param>
/// <param name="MaxTickets">Maximum randomized Lucky Spin Ticket payout.</param>
/// <param name="DiamondChancePercent">Probability (0..99) of Diamonds on top of the Gold.</param>
/// <param name="TicketChancePercent">Probability (0..99) of Lucky Spin Tickets on top of the Gold.</param>
/// <param name="TrainingChancePercent">Probability (0..99) of shortening a skill in training.</param>
/// <param name="MinTrainingMinutes">Minimum minutes taken off the training.</param>
/// <param name="MaxTrainingMinutes">Maximum minutes taken off the training.</param>
public readonly record struct BountyTierSpec(
    BountyTier Tier,
    BountyObjectiveKind ObjectiveKind,
    ushort MinCount,
    ushort MaxCount,
    int MinGold,
    int MaxGold,
    int MinDiamonds,
    int MaxDiamonds,
    ushort MinTickets,
    ushort MaxTickets,
    byte DiamondChancePercent,
    byte TicketChancePercent,
    byte TrainingChancePercent,
    ushort MinTrainingMinutes,
    ushort MaxTrainingMinutes);
