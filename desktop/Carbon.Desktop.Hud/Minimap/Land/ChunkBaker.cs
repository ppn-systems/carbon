// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>Bakes a streamed chunk's ground into the pixels and biomes a map keeps: one texel per tile.</summary>
internal static class ChunkBaker
{
    /// <summary>
    /// Bakes one chunk to RGBA pixels: the biome colour with ledges as cliffs (also across chunk edges when
    /// the neighbouring chunk is loaded in <paramref name="world"/>), a dark shoreline on land touching water, a light rim
    /// on water touching land, darker tree canopies, and buildings (roofs, walls, floors and streets) from
    /// <paramref name="world"/>'s building grid. Allocation-free.
    /// </summary>
    public static void Bake(Chunk2D chunk, ChunkWorld2D? world, IVectorArtLibrary? art, Span<byte> pixelDest, Span<byte> biomeDest = default)
    {
        Chunk2D? north = null;
        Chunk2D? south = null;
        Chunk2D? west = null;
        Chunk2D? east = null;
        if (world is not null)
        {
            _ = world.Chunks.TryGet(chunk.ChunkX, chunk.ChunkY - 1, out north);
            _ = world.Chunks.TryGet(chunk.ChunkX, chunk.ChunkY + 1, out south);
            _ = world.Chunks.TryGet(chunk.ChunkX - 1, chunk.ChunkY, out west);
            _ = world.Chunks.TryGet(chunk.ChunkX + 1, chunk.ChunkY, out east);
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
                LedgeHeights heights = new(
                    n.HeightLevel,
                    Neighbour(chunk, north, south, west, east, lx, ly - 2).HeightLevel,
                    w.HeightLevel,
                    Neighbour(chunk, north, south, west, east, lx - 2, ly).HeightLevel,
                    s.HeightLevel,
                    e.HeightLevel);
                bool water = WaterWading.IsWater(tile.Biome);
                ColorRgba c = LedgeShading.Shade(MinimapPalette.GetTileColor(in tile, art), tile.HeightLevel, in heights, water, baseX + lx, baseY + ly);
                bool touchesOther = WaterWading.IsWater(n.Biome) != water || WaterWading.IsWater(s.Biome) != water ||
                    WaterWading.IsWater(w.Biome) != water || WaterWading.IsWater(e.Biome) != water;
                if (touchesOther)
                {
                    c = water ? Lerp(c, new ColorRgba(255, 255, 255, 255), 0.22f) : MinimapPalette.Scale(c, MinimapPalette.ShoreShade);
                }
                else if (canopy[idx])
                {
                    c = MinimapPalette.Scale(c, MinimapPalette.CanopyShade);
                }

                if (world is not null && world.Buildings.TryGetStructure(baseX + lx, baseY + ly, out StructureTile structure) &&
                    structure.IsOccupied && !structure.IsDestroyed)
                {
                    c = world.Buildings.Roofs.IsRoofedAt(baseX + lx, baseY + ly) ? MinimapPalette.Roof : structure.IsSolid ? MinimapPalette.Wall : MinimapPalette.Paving;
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

    // The tile at a local coordinate up to two steps outside the chunk comes from the loaded neighbour, else the edge tile.
    private static MapTile Neighbour(Chunk2D chunk, Chunk2D? north, Chunk2D? south, Chunk2D? west, Chunk2D? east, int lx, int ly)
    {
        if (ly < 0)
        {
            return north is null ? chunk.GetTile(lx, 0) : north.GetTile(lx, Chunk2D.Size + ly);
        }

        if (ly >= Chunk2D.Size)
        {
            return south is null ? chunk.GetTile(lx, Chunk2D.Size - 1) : south.GetTile(lx, ly - Chunk2D.Size);
        }

        if (lx < 0)
        {
            return west is null ? chunk.GetTile(0, ly) : west.GetTile(Chunk2D.Size + lx, ly);
        }

        if (lx >= Chunk2D.Size)
        {
            return east is null ? chunk.GetTile(Chunk2D.Size - 1, ly) : east.GetTile(lx - Chunk2D.Size, ly);
        }

        return chunk.GetTile(lx, ly);
    }

    private static ColorRgba Lerp(ColorRgba a, ColorRgba b, float t) =>
        new(
            (byte)(a.R + ((b.R - a.R) * t)),
            (byte)(a.G + ((b.G - a.G) * t)),
            (byte)(a.B + ((b.B - a.B) * t)),
            255);
}
