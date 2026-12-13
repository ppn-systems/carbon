// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>
/// Minimap tile colours: the biome's <c>minimapColor</c> from its <c>.cvg.json</c>, shaded by terrain height (higher
/// is lighter, a cliff edge facing north casts a dark line).
/// </summary>
internal static class MinimapPalette
{
    /// <summary>Returns the biome base colour (the art library's, or a built-in fallback when art is missing).</summary>
    internal static ColorRgba GetBiomeColor(BiomeKind biome, IVectorArtLibrary? art)
    {
        if (art is not null && art.TryGetBiome((byte)biome, out CompiledBiomeArt? biomeArt))
        {
            return biomeArt.MinimapColor;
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
            BiomeKind.SkyAbyss => new ColorRgba(59, 130, 246, 255),
            BiomeKind.Cavern => new ColorRgba(74, 82, 100, 255),
            BiomeKind.LushPlains => new ColorRgba(95, 160, 78, 255),
            _ => new ColorRgba(95, 160, 78, 255),
        };
    }

    /// <summary>Returns the shaded colour of one tile.</summary>
    /// <param name="tile">The tile.</param>
    /// <param name="northHeightLevel">Height level of the tile to the north (same as the tile when unknown).</param>
    /// <param name="art">Art library for biome colours.</param>
    /// <param name="westHeightLevel">Optional height level of the tile to the west for east-west contour shading.</param>
    internal static ColorRgba GetTileColor(in MapTile tile, byte northHeightLevel, IVectorArtLibrary? art, byte? westHeightLevel = null)
    {
        ColorRgba baseColor = tile.Biome == BiomeKind.Cavern && tile.IsSolid
            ? new ColorRgba(20, 22, 28, 255)
            : GetBiomeColor(tile.Biome, art);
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

    /// <summary>
    /// Bakes one chunk to RGBA pixels: the biome colour with height shading (cliff contours also across chunk edges when
    /// the neighbouring chunk is loaded in <paramref name="world"/>), a dark shoreline on land touching water, a light rim
    /// on water touching land, darker tree canopies, and buildings (roofs, walls, floors and streets) from
    /// <paramref name="world"/>'s building grid. Allocation-free.
    /// </summary>
    internal static void BakeChunk(Chunk2D chunk, ChunkWorld2D? world, IVectorArtLibrary? art, Span<byte> pixelDest, Span<byte> biomeDest = default)
    {
        Chunk2D? north = null;
        Chunk2D? south = null;
        Chunk2D? west = null;
        Chunk2D? east = null;
        if (world is not null)
        {
            _ = world.TryGetChunk(chunk.ChunkX, chunk.ChunkY - 1, out north);
            _ = world.TryGetChunk(chunk.ChunkX, chunk.ChunkY + 1, out south);
            _ = world.TryGetChunk(chunk.ChunkX - 1, chunk.ChunkY, out west);
            _ = world.TryGetChunk(chunk.ChunkX + 1, chunk.ChunkY, out east);
        }

        Span<bool> canopy = stackalloc bool[Chunk2D.Size * Chunk2D.Size];
        foreach (MapProp prop in chunk.Props)
        {
            if (MapProp.IsTree(prop.Type) && prop.HasCanopy && (uint)prop.LocalTileX < Chunk2D.Size && (uint)prop.LocalTileY < Chunk2D.Size)
            {
                canopy[(prop.LocalTileY * Chunk2D.Size) + prop.LocalTileX] = true;
            }
        }

        int baseX = chunk.ChunkX * Chunk2D.Size;
        int baseY = chunk.ChunkY * Chunk2D.Size;
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                ref readonly MapTile tile = ref chunk.GetTile(lx, ly);
                MapTile n = Neighbour(chunk, north, south, west, east, lx, ly - 1);
                MapTile s = Neighbour(chunk, north, south, west, east, lx, ly + 1);
                MapTile w = Neighbour(chunk, north, south, west, east, lx - 1, ly);
                MapTile e = Neighbour(chunk, north, south, west, east, lx + 1, ly);
                int idx = (ly * Chunk2D.Size) + lx;
                ColorRgba c = GetTileColor(in tile, n.HeightLevel, art, w.HeightLevel);
                bool water = WaterWading.IsWater(tile.Biome);
                bool touchesOther = WaterWading.IsWater(n.Biome) != water || WaterWading.IsWater(s.Biome) != water ||
                    WaterWading.IsWater(w.Biome) != water || WaterWading.IsWater(e.Biome) != water;
                if (touchesOther)
                {
                    c = water ? Lerp(c, new ColorRgba(255, 255, 255, 255), 0.22f) : Scale(c, ShoreShade);
                }
                else if (canopy[idx])
                {
                    c = Scale(c, CanopyShade);
                }

                if (world is not null && world.Buildings.TryGetStructure(baseX + lx, baseY + ly, out StructureTile structure) &&
                    structure.IsOccupied && !structure.IsDestroyed)
                {
                    c = world.Buildings.IsRoofedAt(baseX + lx, baseY + ly) ? Roof : structure.IsSolid ? Wall : Paving;
                }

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

    // The tile at a local coordinate one step outside the chunk comes from the loaded neighbour, else the edge tile itself.
    private static MapTile Neighbour(Chunk2D chunk, Chunk2D? north, Chunk2D? south, Chunk2D? west, Chunk2D? east, int lx, int ly)
    {
        const int Last = Chunk2D.Size - 1;
        if (ly < 0)
        {
            return north is null ? chunk.GetTile(lx, 0) : north.GetTile(lx, Last);
        }

        if (ly > Last)
        {
            return south is null ? chunk.GetTile(lx, Last) : south.GetTile(lx, 0);
        }

        if (lx < 0)
        {
            return west is null ? chunk.GetTile(0, ly) : west.GetTile(Last, ly);
        }

        if (lx > Last)
        {
            return east is null ? chunk.GetTile(Last, ly) : east.GetTile(0, ly);
        }

        return chunk.GetTile(lx, ly);
    }

    private static ColorRgba Lerp(ColorRgba a, ColorRgba b, float t) =>
        new(
            (byte)(a.R + ((b.R - a.R) * t)),
            (byte)(a.G + ((b.G - a.G) * t)),
            (byte)(a.B + ((b.B - a.B) * t)),
            255);

    private static ColorRgba Scale(ColorRgba color, float factor) =>
        new(
            (byte)Math.Clamp((int)MathF.Round(color.R * factor), 0, 255),
            (byte)Math.Clamp((int)MathF.Round(color.G * factor), 0, 255),
            (byte)Math.Clamp((int)MathF.Round(color.B * factor), 0, 255),
            255);
}
