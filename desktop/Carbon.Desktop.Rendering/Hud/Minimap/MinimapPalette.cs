// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Desktop.Rendering.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.Hud.Minimap;

/// <summary>
/// Minimap tile colours: the biome's <c>minimapColor</c> from its <c>.cvg.json</c>, shaded by terrain height (higher
/// is lighter, a cliff edge facing north casts a dark line).
/// </summary>
internal static class MinimapPalette
{
    /// <summary>Returns the biome base colour (the art library's, or a built-in fallback when art is missing).</summary>
    internal static ColorRgba GetBiomeColor(BiomeType biome, IVectorArtStore? art)
    {
        if (art is not null && art.TryGetBiome((byte)biome, out CompiledBiomeArt? biomeArt))
        {
            return biomeArt.MinimapColor;
        }

        return biome switch
        {
            BiomeType.DeepOcean => new ColorRgba(22, 58, 110, 255),
            BiomeType.ShallowWater => new ColorRgba(46, 125, 192, 255),
            BiomeType.BeachSand => new ColorRgba(234, 217, 164, 255),
            BiomeType.AncientForest => new ColorRgba(42, 107, 56, 255),
            BiomeType.MistySwamp => new ColorRgba(86, 105, 74, 255),
            BiomeType.DuneDesert => new ColorRgba(221, 174, 94, 255),
            BiomeType.Savanna => new ColorRgba(185, 169, 86, 255),
            BiomeType.RedMesa => new ColorRgba(180, 90, 56, 255),
            BiomeType.TropicalJungle => new ColorRgba(30, 140, 90, 255),
            BiomeType.FrozenTundra => new ColorRgba(211, 225, 236, 255),
            BiomeType.AlpinePeaks => new ColorRgba(154, 163, 174, 255),
            BiomeType.VolcanicAshland => new ColorRgba(78, 66, 68, 255),
            BiomeType.BlossomWoods => new ColorRgba(180, 139, 164, 255),
            BiomeType.SkyAbyss => new ColorRgba(147, 197, 253, 255),
            BiomeType.LushPlains => new ColorRgba(95, 160, 78, 255),
            _ => new ColorRgba(95, 160, 78, 255),
        };
    }

    /// <summary>Returns the shaded colour of one tile.</summary>
    /// <param name="tile">The tile.</param>
    /// <param name="northHeightLevel">Height level of the tile to the north (same as the tile when unknown).</param>
    /// <param name="art">Art library for biome colours.</param>
    /// <param name="westHeightLevel">Optional height level of the tile to the west for east-west contour shading.</param>
    internal static ColorRgba GetTileColor(in MapTile tile, byte northHeightLevel, IVectorArtStore? art, byte? westHeightLevel = null)
    {
        ColorRgba baseColor = GetBiomeColor(tile.Biome, art);
        float shade = 0.92f + (0.05f * Math.Min((int)tile.HeightLevel, 3));
        if (northHeightLevel < tile.HeightLevel)
        {
            shade *= 1.12f; // lit cliff top
        }
        else if (northHeightLevel > tile.HeightLevel)
        {
            shade *= 0.72f; // shadow under a cliff
        }
        else if (westHeightLevel is byte wH && wH != tile.HeightLevel)
        {
            shade *= wH > tile.HeightLevel ? 0.80f : 1.08f; // crisp east-west cliff contour
        }

        return Scale(baseColor, shade);
    }

    /// <summary>
    /// Bakes one chunk's <c>Chunk2D.Size x Chunk2D.Size</c> RGBA pixels and optional tile biome IDs cleanly in one pass.
    /// </summary>
    internal static void BakeChunk(Chunk2D chunk, IVectorArtStore? art, Span<byte> pixelDest, Span<byte> biomeDest = default)
    {
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                ref readonly MapTile tile = ref chunk.GetTile(lx, ly);
                byte north = ly > 0 ? chunk.GetTile(lx, ly - 1).HeightLevel : tile.HeightLevel;
                byte west = lx > 0 ? chunk.GetTile(lx - 1, ly).HeightLevel : tile.HeightLevel;
                ColorRgba c = GetTileColor(in tile, north, art, west);
                int idx = (ly * Chunk2D.Size) + lx;
                if (!biomeDest.IsEmpty)
                {
                    biomeDest[idx] = (byte)tile.Biome;
                }

                int o = idx * 4;
                pixelDest[o] = c.R;
                pixelDest[o + 1] = c.G;
                pixelDest[o + 2] = c.B;
                pixelDest[o + 3] = 255;
            }
        }
    }

    private static ColorRgba Scale(ColorRgba color, float factor) =>
        new(
            (byte)Math.Clamp((int)MathF.Round(color.R * factor), 0, 255),
            (byte)Math.Clamp((int)MathF.Round(color.G * factor), 0, 255),
            (byte)Math.Clamp((int)MathF.Round(color.B * factor), 0, 255),
            255);
}
