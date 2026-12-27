// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures.Bounties;

/// <summary>
/// Immutable specification of a daily bounty rank's count range and mystery reward pool (Gold, Diamonds, or Lucky Spin Tickets) (ADR-077).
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
/// <param name="DiamondChancePercent">Probability (0..99) of rolling Diamonds instead of Gold.</param>
/// <param name="TicketChancePercent">Probability (0..99) of rolling Lucky Spin Tickets instead of Gold/Diamonds.</param>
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
    byte TicketChancePercent);
