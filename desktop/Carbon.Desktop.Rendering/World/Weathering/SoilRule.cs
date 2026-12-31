// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>Which ground keeps the print of who walks on it.</summary>
internal static class SoilRule
{
    /// <summary>Gets the soil of a land of <paramref name="biome"/>.</summary>
    public static Soil Of(BiomeKind biome)
    {
        if (SnowLand.Is(biome))
        {
            return Soil.Snow;
        }

        if (biome is BiomeKind.BeachSand or BiomeKind.DuneDesert)
        {
            return Soil.Sand;
        }

        return biome == BiomeKind.MistySwamp ? Soil.Mud : Soil.None;
    }
}
