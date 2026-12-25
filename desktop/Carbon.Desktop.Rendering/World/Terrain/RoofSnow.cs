// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>Which ground puts snow on the roof of the house that stands on it, whatever the roof is made of.</summary>
internal static class RoofSnow
{
    /// <summary>Whether snow lies on the roofs of houses on <paramref name="ground"/>.</summary>
    public static bool LiesOn(BiomeKind ground) => ground is BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks;
}
