// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.Common.LightingAndWeather;

/// <summary>Which land takes snow: what falls there, what lies on its roofs and what its ground keeps.</summary>
internal static class SnowLand
{
    /// <summary>Gets whether it snows on <paramref name="ground"/> instead of raining.</summary>
    public static bool Is(BiomeKind ground) => ground is BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks;
}
