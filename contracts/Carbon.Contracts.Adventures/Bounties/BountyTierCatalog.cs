// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures.Bounties;

/// <summary>
/// Authoritative catalog mapping each daily bounty slot (<c>0..7</c>) to its rank specification and daily turn limit (ADR-077).
/// </summary>
public static class BountyTierCatalog
{
    /// <summary>Total number of bounty ranks/slots on the board.</summary>
    public const int TierCount = 8;

    /// <summary>Maximum number of bounty contracts a character may accept per world day.</summary>
    public const byte MaxDailyTurns = 10;

    // The kind of a hunting slot is nominal: a contract is a cavern hunt when the species it names lives there.
    private static readonly BountyTierSpec[] s_specs =
    [
        new(BountyTier.Wood, BountyObjectiveKind.KillOverworldMonster, MinCount: 5, MaxCount: 9, MinGold: 40, MaxGold: 90, MinDiamonds: 1, MaxDiamonds: 2, MinTickets: 1, MaxTickets: 1, DiamondChancePercent: 14, TicketChancePercent: 4, TrainingChancePercent: 20, MinTrainingMinutes: 5, MaxTrainingMinutes: 10),
        new(BountyTier.Bronze, BountyObjectiveKind.KillOverworldMonster, MinCount: 7, MaxCount: 12, MinGold: 90, MaxGold: 170, MinDiamonds: 1, MaxDiamonds: 3, MinTickets: 1, MaxTickets: 1, DiamondChancePercent: 16, TicketChancePercent: 6, TrainingChancePercent: 25, MinTrainingMinutes: 10, MaxTrainingMinutes: 15),
        new(BountyTier.Iron, BountyObjectiveKind.KillOverworldMonster, MinCount: 10, MaxCount: 16, MinGold: 170, MaxGold: 260, MinDiamonds: 2, MaxDiamonds: 4, MinTickets: 1, MaxTickets: 1, DiamondChancePercent: 18, TicketChancePercent: 8, TrainingChancePercent: 30, MinTrainingMinutes: 15, MaxTrainingMinutes: 30),
        new(BountyTier.Silver, BountyObjectiveKind.KillOverworldMonster, MinCount: 12, MaxCount: 20, MinGold: 300, MaxGold: 520, MinDiamonds: 3, MaxDiamonds: 6, MinTickets: 1, MaxTickets: 1, DiamondChancePercent: 20, TicketChancePercent: 10, TrainingChancePercent: 35, MinTrainingMinutes: 20, MaxTrainingMinutes: 40),
        new(BountyTier.Gold, BountyObjectiveKind.KillCavernMonster, MinCount: 15, MaxCount: 24, MinGold: 520, MaxGold: 880, MinDiamonds: 5, MaxDiamonds: 9, MinTickets: 1, MaxTickets: 2, DiamondChancePercent: 22, TicketChancePercent: 13, TrainingChancePercent: 40, MinTrainingMinutes: 30, MaxTrainingMinutes: 60),
        new(BountyTier.Platinum, BountyObjectiveKind.KillCavernMonster, MinCount: 18, MaxCount: 28, MinGold: 880, MaxGold: 1_450, MinDiamonds: 8, MaxDiamonds: 14, MinTickets: 1, MaxTickets: 2, DiamondChancePercent: 24, TicketChancePercent: 16, TrainingChancePercent: 45, MinTrainingMinutes: 45, MaxTrainingMinutes: 90),
        new(BountyTier.Mythril, BountyObjectiveKind.KillBossOrElite, MinCount: 1, MaxCount: 1, MinGold: 1_400, MaxGold: 2_300, MinDiamonds: 12, MaxDiamonds: 22, MinTickets: 1, MaxTickets: 2, DiamondChancePercent: 25, TicketChancePercent: 20, TrainingChancePercent: 50, MinTrainingMinutes: 60, MaxTrainingMinutes: 120),
        new(BountyTier.Mythic, BountyObjectiveKind.KillBossOrElite, MinCount: 1, MaxCount: 2, MinGold: 2_300, MaxGold: 3_800, MinDiamonds: 20, MaxDiamonds: 35, MinTickets: 2, MaxTickets: 3, DiamondChancePercent: 27, TicketChancePercent: 25, TrainingChancePercent: 60, MinTrainingMinutes: 120, MaxTrainingMinutes: 240),
    ];

    /// <summary>Gets the tier specification for board slot <paramref name="slotIndex"/>.</summary>
    public static BountyTierSpec ForSlot(int slotIndex) =>
        s_specs[(uint)slotIndex < (uint)s_specs.Length ? slotIndex : 0];
}
