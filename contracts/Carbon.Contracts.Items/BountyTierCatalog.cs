// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items;

/// <summary>
/// Authoritative catalog mapping each daily bounty slot (<c>0..3</c>) to its rank specification (ADR-077).
/// </summary>
public static class BountyTierCatalog
{
    /// <summary>Total number of bounty ranks/slots on the board.</summary>
    public const int TierCount = 4;

    private static readonly BountyTierSpec[] s_specs =
    [
        new(BountyTier.Bronze, BountyObjectiveKind.KillOverworldMonster, MinCount: 6, MaxCount: 12, MinGold: 80, MaxGold: 160, RewardPotential: 1_800UL, RewardDiamonds: 2),
        new(BountyTier.Iron, BountyObjectiveKind.KillOverworldMonster, MinCount: 10, MaxCount: 18, MinGold: 180, MaxGold: 320, RewardPotential: 4_200UL, RewardDiamonds: 4),
        new(BountyTier.Silver, BountyObjectiveKind.KillCavernMonster, MinCount: 14, MaxCount: 24, MinGold: 380, MaxGold: 650, RewardPotential: 9_500UL, RewardDiamonds: 7),
        new(BountyTier.Gold, BountyObjectiveKind.KillBossOrElite, MinCount: 1, MaxCount: 3, MinGold: 750, MaxGold: 1_250, RewardPotential: 22_000UL, RewardDiamonds: 15),
    ];

    /// <summary>Gets the tier specification for board slot <paramref name="slotIndex"/>.</summary>
    public static BountyTierSpec ForSlot(int slotIndex) =>
        s_specs[(uint)slotIndex < (uint)s_specs.Length ? slotIndex : 0];
}
