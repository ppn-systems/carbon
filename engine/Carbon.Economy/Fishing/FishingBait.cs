// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Fishing;

/// <summary>A validated bait of <see cref="FishingTable"/>; <see cref="None"/> is a bare hook.</summary>
/// <param name="ItemId">Bait item id.</param>
/// <param name="WaitMultiplier">What the wait for a bite is multiplied by.</param>
/// <param name="RareBoost">What the weight of a rare fish among those that bite is multiplied by.</param>
/// <param name="ZoneBonus">What the zone of a contest grows by, in track units.</param>
/// <param name="SmallBoost">What the rod's share of small fish is multiplied by.</param>
/// <param name="CommonBoost">The same for common fish.</param>
/// <param name="LargeBoost">The same for large fish.</param>
/// <param name="GiantBoost">The same for giants.</param>
public readonly record struct FishingBait(
    uint ItemId, float WaitMultiplier, float RareBoost, int ZoneBonus, float SmallBoost, float CommonBoost, float LargeBoost, float GiantBoost)
{
    /// <summary>Gets a hook without bait, which changes nothing.</summary>
    public static FishingBait None { get; } = new(0U, 1f, 1f, 0, 1f, 1f, 1f, 1f);
}
