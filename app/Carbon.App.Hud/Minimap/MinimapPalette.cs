// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.App.Hud.Minimap;

/// <summary>
/// Map tile colours: the biome's <c>minimapColor</c> from its <c>.cvg.json</c>, a little lighter the higher the ground.
/// </summary>
internal static class MinimapPalette
{
    /// <summary>Returns the biome base colour (the art library's, or a built-in fallback when art is missing).</summary>
    internal static ColorRgba GetBiomeColor(BiomeKind biome, IVectorArtLibrary? art)
    {
        if (art is not null && art.TryGetBiome((byte)biome, out CompiledBiomeArt? biomeArt))
        {
            return biomeArt.Ground.MinimapColor;
        }

        return biome switch
        {
            BiomeKind.DeepOcean => new ColorRgba(22, 58, 110, 255),
            BiomeKind.ShallowWater => new ColorRgba(46, 125, 192, 255),
            BiomeKind.BeachSand => new ColorRgba(234, 217, 164, 255),
            BiomeKind.AncientForest => new ColorRgba(42, 107, 56, 255),
            BiomeKind.MistySwamp => new ColorRgba(86, 105, 74, 255),
            BiomeKind.DuneDesert => new ColorRgba(221, 174, 94, 255),
            BiomeKind.Savanna => new ColorRgba(185, 169, 86, 255),
            BiomeKind.RedMesa => new ColorRgba(180, 90, 56, 255),
            BiomeKind.TropicalJungle => new ColorRgba(30, 140, 90, 255),
            BiomeKind.FrozenTundra => new ColorRgba(211, 225, 236, 255),
            BiomeKind.AlpinePeaks => new ColorRgba(154, 163, 174, 255),
            BiomeKind.VolcanicAshland => new ColorRgba(78, 66, 68, 255),
            BiomeKind.BlossomWoods => new ColorRgba(180, 139, 164, 255),
            BiomeKind.SkyAbyss => new ColorRgba(27, 32, 54, 255),
            BiomeKind.Cavern => new ColorRgba(74, 82, 100, 255),
            BiomeKind.LushPlains => new ColorRgba(95, 160, 78, 255),
            BiomeKind.GlowcapForest => new ColorRgba(31, 74, 69, 255),
            BiomeKind.SunlessShore => new ColorRgba(90, 88, 72, 255),
            BiomeKind.CrystalForest => new ColorRgba(61, 52, 88, 255),
            BiomeKind.SeaOfFire => new ColorRgba(44, 24, 20, 255),
            _ => new ColorRgba(95, 160, 78, 255),
        };
    }

    /// <summary>Returns the flat colour of one tile: its biome's, a little lighter the higher it lies.</summary>
    /// <param name="tile">The tile.</param>
    /// <param name="art">Art library for biome colours.</param>
    internal static ColorRgba GetTileColor(in MapTile tile, IVectorArtLibrary? art)
    {
        ColorRgba baseColor = BiomeLand.IsLava(in tile) ? new ColorRgba(214, 92, 30, 255)
            : BiomeLand.IsUnderground(tile.Biome) && tile.IsSolid ? new ColorRgba(20, 22, 28, 255)
            : GetBiomeColor(tile.Biome, art);
        return Scale(baseColor, 0.92f + (0.05f * Math.Min((int)tile.HeightLevel, 3)));
    }

    /// <summary>Roof colour of a roofed building tile on the map.</summary>
    internal static readonly ColorRgba Roof = new(150, 86, 64, 255);

    /// <summary>Colour of an unroofed wall or fence tile on the map.</summary>
    internal static readonly ColorRgba Wall = new(92, 74, 62, 255);

    /// <summary>Colour of a floor or street tile on the map.</summary>
    internal static readonly ColorRgba Paving = new(178, 172, 158, 255);

    /// <summary>Land tiles touching water are darkened by this factor (a shoreline).</summary>
    internal const float ShoreShade = 0.78f;

    /// <summary>Tiles under a full-grown tree canopy are darkened by this factor.</summary>
    internal const float CanopyShade = 0.84f;

    internal static ColorRgba Scale(ColorRgba color, float factor) =>
        new(
            (byte)Math.Clamp((int)MathF.Round(color.R * factor), 0, 255),
            (byte)Math.Clamp((int)MathF.Round(color.G * factor), 0, 255),
            (byte)Math.Clamp((int)MathF.Round(color.B * factor), 0, 255),
            255);
}
