// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Bounties;

namespace Carbon.Application.Bounties;

/// <summary>A rank means a strength (ADR-077 D4): the levels a species may start at to be hunted under it.</summary>
public static class BountyRankLevels
{
    /// <summary>
    /// Whether a common species that starts at <paramref name="minLevel"/> belongs to <paramref name="tier"/>, wherever it
    /// lives. The ranks above Platinum name bosses, not levels.
    /// </summary>
    public static bool Admits(BountyTier tier, int minLevel) => tier switch
    {
        BountyTier.Wood => minLevel <= 6,
        BountyTier.Bronze => minLevel <= 12,
        BountyTier.Iron => minLevel is >= 6 and <= 20,
        BountyTier.Silver => minLevel is >= 12 and <= 30,
        BountyTier.Gold => minLevel >= 18,
        BountyTier.Platinum => minLevel >= 24,
        BountyTier.Mythril or BountyTier.Mythic or _ => false,
    };
}
