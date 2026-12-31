// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio.Creatures;

/// <summary>The gait of each animal one rides, by its item (<c>items.json</c>).</summary>
internal static class MountGaits
{
    /// <summary>Gets the gait, or <see langword="null"/> for a mount the game does not ship (a mod's).</summary>
    public static Gait? Of(ushort itemId) => itemId switch
    {
        // brown_horse, forest_stag
        440 or 442 => Gait.Hooves,
        // grey_wolf: its paws sound as steps do.
        441 => Gait.Feet,
        _ => null,
    };
}
