// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;

namespace Carbon.Maps.Caverns;

/// <summary>
/// How hard a great rock is by the band of the ores it lies among (ADR-228 D4): the pick of that tier opens every rock of
/// it. It says nothing of what the rock holds.
/// </summary>
internal static class GreatRockHardness
{
    /// <summary>Gets the durability and tool tier of a great rock of a band that starts at <paramref name="minTier"/>.</summary>
    public static PropDestructibility Of(int minTier) => minTier switch
    {
        >= 3 => PropDestructibility.Create(4600f, 4),
        >= 1 => PropDestructibility.Create(3600f, 3),
        _ => PropDestructibility.Create(1640f, 2),
    };
}
