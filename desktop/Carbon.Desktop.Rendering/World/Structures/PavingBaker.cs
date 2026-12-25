// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Math;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>Bakes stone floors: slabs across tiles, their cracks and moss, the curb and the grass that leans over it.</summary>
internal static class PavingBaker
{
    // Paving: cells of 16 units are grouped into slabs of 1x1, 2x1 and 2x2 cells inside blocks of 2x2 tiles (4x4 cells).
    // Every other row of blocks is shifted by a tile, so the block edges never line up into a grid. A slab is a pure
    // function of world cells, so tiles and chunks bake their own part of it and always agree.
    private const int BlockCells = 4;

    // A block is one patch of stone of one hue, or two where it holds eight slabs or more: a patch is 4 to 7 slabs.
    private const int SlabsForTwoPatches = 8;

    // The ring of warm stone around a waystone, in cells of half a tile from its centre, and how far a tile looks for one.
    private const float RingInner = 4f;
    private const float RingOuter = 5.6f;
    private const int RingReachTiles = 4;

    private static readonly ColorRgba[] s_hues =
    [
        new(126, 132, 144, 255), // #7E8490
        new(134, 128, 120, 255), // #868078, the warm one
        new(116, 122, 136, 255), // #747A88
    ];

    private static readonly ColorRgba s_ring = new(142, 130, 113, 255); // #8E8271
    private static readonly ColorRgba s_slabLight = new(255, 250, 235, 62);
    private static readonly ColorRgba s_slabShade = SunShadow.Shade(86);
    private static readonly ColorRgba s_crack = new(92, 97, 107, 255);
    private static readonly ColorRgba s_moss = new(86, 112, 74, 255);
    private static readonly ColorRgba s_mossLight = new(112, 140, 90, 255);
    private static readonly ColorRgba s_curb = new(92, 96, 107, 255);
    private static readonly ColorRgba s_curbLight = new(124, 131, 145, 255); // #7C8391
    private static readonly ColorRgba s_tuft = new(79, 138, 69, 255);
    private static readonly ColorRgba s_tuftTip = new(123, 184, 92, 255);

    /// <summary>One paving slab, in world cells of half a tile.</summary>
    /// <param name="X">Left cell of the slab.</param>
    /// <param name="Y">Upper cell of the slab.</param>
    /// <param name="Width">Cells it is wide.</param>
    /// <param name="Height">Cells it is high.</param>
    /// <param name="Hash">The hash of its upper left cell.</param>
    /// <param name="Index">Which slab of its block this is, counted from the upper left.</param>
    /// <param name="Count">How many slabs its block holds.</param>
    internal readonly record struct Slab(int X, int Y, int Width, int Height, uint Hash, int Index, int Count)
    {
        /// <summary>Which patch of its block the slab belongs to.</summary>
        public int Patch => this.Count >= SlabsForTwoPatches ? this.Index * 2 / this.Count : 0;

        /// <summary>The hue of the slab's patch, one of three.</summary>
        public int Hue => (int)(TileVariation.TileHash((this.BlockX * 3) + this.Patch, this.BlockY + 41) % 3u);

        /// <summary>Block row the slab lies in.</summary>
        public int BlockY => DeterministicMath.FloorDiv(this.Y, BlockCells);

        /// <summary>Block column the slab lies in; every other row of blocks is shifted by a tile.</summary>
        public int BlockX => DeterministicMath.FloorDiv(this.X + ((this.BlockY & 1) * (BlockCells / 2)), BlockCells);

        /// <summary>
        /// Gets whether the slab is one of the worn ones: a group of 2 to 4 neighbours in one block of five, about one group
        /// to forty slabs.
        /// </summary>
        public bool Worn
        {
            get
            {
                uint block = TileVariation.TileHash(this.BlockX + 17, (this.BlockY * 5) + 3);
                if (block % 5u != 0u)
                {
                    return false;
                }

                int size = 2 + (int)((block >> 8) % 3u);
                int first = (int)((block >> 16) % (uint)Math.Max(1, this.Count - size + 1));
                return this.Index >= first && this.Index < first + size;
            }
        }
    }

    /// <summary>Gets the slab that covers the world cell (<paramref name="cellX"/>, <paramref name="cellY"/>).</summary>
    internal static Slab SlabAt(int cellX, int cellY)
    {
        int blockY = DeterministicMath.FloorDiv(cellY, BlockCells);
        int shift = (blockY & 1) * (BlockCells / 2);
        int blockX = DeterministicMath.FloorDiv(cellX + shift, BlockCells);
        int originX = (blockX * BlockCells) - shift;
        int originY = blockY * BlockCells;
        int localX = cellX - originX;
        int localY = cellY - originY;

        int taken = 0; // one bit per cell of the block
        int count = 0;
        Slab found = default;
        for (int y = 0; y < BlockCells; y++)
        {
            for (int x = 0; x < BlockCells; x++)
            {
                if ((taken & (1 << ((y * BlockCells) + x))) != 0)
                {
                    continue;
                }

                uint hash = TileVariation.TileHash(originX + x, originY + y);
                uint pick = hash % 8u;
                bool wideFits = x + 1 < BlockCells && (taken & (1 << ((y * BlockCells) + x + 1))) == 0;
                int width = pick < 6u && wideFits ? 2 : 1;
                int height = pick < 2u && width == 2 && y + 1 < BlockCells ? 2 : 1;
                for (int dy = 0; dy < height; dy++)
                {
                    for (int dx = 0; dx < width; dx++)
                    {
                        taken |= 1 << (((y + dy) * BlockCells) + x + dx);
                    }
                }

                if (localX >= x && localX < x + width && localY >= y && localY < y + height)
                {
                    found = new Slab(originX + x, originY + y, width, height, hash, count, 0);
                }

                count++;
            }
        }

        return found with { Count = count };
    }

    /// <summary>Bakes the part of the slabs that lies in one tile, their wear and the edge of the paving.</summary>
    public static void Bake(
        in StructureSurface t,
        int wtx,
        int wty,
        float x,
        float y,
        float s,
        float u,
        bool hasN,
        bool hasE,
        bool hasS,
        bool hasW,
        ChunkWorld2D world)
    {
        int firstX = wtx * 2;
        int firstY = wty * 2;
        float cell = s * 0.5f;
        bool ringed = TryFindWaystone(world, wtx, wty, out Vector2 waystone);
        for (int cy = firstY; cy < firstY + 2; cy++)
        {
            for (int cx = firstX; cx < firstX + 2; cx++)
            {
                Slab slab = SlabAt(cx, cy);
                if (cx != Math.Max(slab.X, firstX) || cy != Math.Max(slab.Y, firstY))
                {
                    continue; // an earlier cell of this tile already drew the slab's part in it
                }

                int endX = Math.Min(slab.X + slab.Width, firstX + 2);
                int endY = Math.Min(slab.Y + slab.Height, firstY + 2);
                float px = x + ((cx - firstX) * cell);
                float py = y + ((cy - firstY) * cell);
                float w = (endX - cx) * cell;
                float h = (endY - cy) * cell;
                Vector2 centre = new(slab.X + (slab.Width * 0.5f), slab.Y + (slab.Height * 0.5f));
                float from = ringed ? Vector2.Distance(centre, waystone) : 0f;
                t.Rect(px, py, w, h, SlabColor(in slab, ringed && from >= RingInner && from < RingOuter));
                if (slab.Y == cy)
                {
                    t.Rect(px, py, w, u, s_slabLight);
                }

                if (slab.X == cx)
                {
                    t.Rect(px, py, u, h, s_slabLight);
                }

                if (slab.Y + slab.Height == endY)
                {
                    t.Rect(px, py + h - u, w, u, s_slabShade);
                }

                if (slab.X + slab.Width == endX)
                {
                    t.Rect(px + w - u, py, u, h, s_slabShade);
                }

                if (slab.X == cx && slab.Y == cy && slab.Worn)
                {
                    BakeSlabWear(in t, px, py, u, slab, world.PeekTileAtWorld(wtx, wty).Biome);
                }
            }
        }

        BakePavingEdge(in t, wtx, wty, x, y, s, u, hasN, hasE, hasS, hasW, world);
    }

    private static ColorRgba SlabColor(in Slab slab, bool ring)
    {
        ColorRgba stone = ring ? s_ring : s_hues[slab.Hue];
        float value = ((slab.Hash >> 8) % 3u) switch
        {
            0u => 0.97f,
            1u => 1.0f,
            _ => 1.025f,
        };
        return new ColorRgba(
            (byte)Math.Min(255f, stone.R * value),
            (byte)Math.Min(255f, stone.G * value),
            (byte)Math.Min(255f, stone.B * value),
            255);
    }

    // The waystone near this tile, as the centre of its tile in cells.
    private static bool TryFindWaystone(ChunkWorld2D world, int wtx, int wty, out Vector2 centre)
    {
        for (int dy = -RingReachTiles; dy <= RingReachTiles; dy++)
        {
            for (int dx = -RingReachTiles; dx <= RingReachTiles; dx++)
            {
                if (world.Buildings.TryGetStructure(wtx + dx, wty + dy, out StructureTile structure)
                    && structure.Type == StructureKind.Waystone)
                {
                    centre = new Vector2(((wtx + dx) * 2) + 1, ((wty + dy) * 2) + 1);
                    return true;
                }
            }
        }

        centre = default;
        return false;
    }

    // Moss on a worn slab where the ground is green, more often where it is wet, and a crack otherwise, in its first cell.
    private static void BakeSlabWear(in StructureSurface t, float px, float py, float u, in Slab slab, BiomeKind ground)
    {
        uint moss = ground == BiomeKind.MistySwamp ? 70u : IsGreen(ground) ? 40u : 0u;
        if ((slab.Hash >> 12) % 100u >= moss)
        {
            float lean = ((slab.Hash >> 25) & 1u) == 0 ? 2f * u : -2f * u;
            float cx = px + ((6f + ((slab.Hash >> 20) % 4u)) * u);
            float cy = py + ((2f + ((slab.Hash >> 23) % 3u)) * u);
            for (int step = 0; step < 3; step++)
            {
                float sx = cx + (step * lean);
                float sy = cy + (step * 3f * u);
                t.Rect(sx, sy, 1.5f * u, 3.6f * u, s_crack);
                t.Rect(sx + (lean > 0f ? u : -u), sy + (2.6f * u), 1.5f * u, 1.5f * u, s_crack);
            }
        }
        else
        {
            float mx = px + (((slab.Hash >> 20) & 1u) == 0 ? 1f * u : 7f * u);
            float my = py + (((slab.Hash >> 21) & 1u) == 0 ? 1f * u : 9f * u);
            t.Rect(mx + (1f * u), my, 5f * u, 2f * u, s_moss);
            t.Rect(mx, my + (2f * u), 8f * u, 3f * u, s_moss);
            t.Rect(mx + (3f * u), my + (5f * u), 4f * u, 1.5f * u, s_moss);
            t.Rect(mx + (2f * u), my + u, 2f * u, 1.5f * u, s_mossLight);
            t.Rect(mx + (5f * u), my + (3f * u), 1.5f * u, 1.5f * u, s_mossLight);
        }
    }

    // The curb where the paving ends, and grass leaning over it where grass grows beyond.
    private static void BakePavingEdge(
        in StructureSurface t,
        int wtx,
        int wty,
        float x,
        float y,
        float s,
        float u,
        bool hasN,
        bool hasE,
        bool hasS,
        bool hasW,
        ChunkWorld2D world)
    {
        float curb = 2f * u;
        if (!hasN)
        {
            t.Rect(x, y, s, curb, s_curb);
            t.Rect(x, y, s, u, s_curbLight);
        }

        if (!hasW)
        {
            t.Rect(x, y, curb, s, s_curb);
            t.Rect(x, y, u, s, s_curbLight);
        }

        if (!hasS)
        {
            t.Rect(x, y + s - curb, s, curb, s_curb);
        }

        if (!hasE)
        {
            t.Rect(x + s - curb, y, curb, s, s_curb);
        }

        if (!hasN && IsGrass(world, wtx, wty - 1))
        {
            BakeTufts(in t, TileVariation.TileHash(wtx, wty * 4), x, y, s, u, 1f, 0f, 0f, 1f);
        }

        if (!hasS && IsGrass(world, wtx, wty + 1))
        {
            BakeTufts(in t, TileVariation.TileHash(wtx, (wty * 4) + 1), x, y + s, s, u, 1f, 0f, 0f, -1f);
        }

        if (!hasW && IsGrass(world, wtx - 1, wty))
        {
            BakeTufts(in t, TileVariation.TileHash(wtx, (wty * 4) + 2), x, y, s, u, 0f, 1f, 1f, 0f);
        }

        if (!hasE && IsGrass(world, wtx + 1, wty))
        {
            BakeTufts(in t, TileVariation.TileHash(wtx, (wty * 4) + 3), x + s, y, s, u, 0f, 1f, -1f, 0f);
        }
    }

    private static bool IsGreen(BiomeKind biome) => biome is
        BiomeKind.LushPlains or BiomeKind.AncientForest or BiomeKind.BlossomWoods or BiomeKind.TropicalJungle or
        BiomeKind.MistySwamp or BiomeKind.Savanna;

    private static bool IsGrass(ChunkWorld2D world, int tx, int ty) => IsGreen(world.PeekTileAtWorld(tx, ty).Biome);

    // Grass in clumps along an edge that starts at (x, y) and runs along (ax, ay); (ix, iy) points into the paving.
    // Bare curb of 2 to 5 units, or a longer stretch now and then, then blades of uneven length that reach both over
    // the slab and back over the ground.
    private static void BakeTufts(in StructureSurface t, uint hash, float x, float y, float s, float u, float ax, float ay, float ix, float iy)
    {
        float end = s / u;
        float at = hash % 4u;
        for (int i = 0; at < end - 3f; i++)
        {
            uint roll = TileVariation.TileHash((int)(hash >> 3), i);
            if (roll % 4u == 0u)
            {
                at += 6f + ((roll >> 4) % 6u);
                continue;
            }

            int blades = 2 + (int)((roll >> 8) % 4u);
            for (int blade = 0; blade < blades && at < end - 1f; blade++)
            {
                uint bit = roll >> (10 + (blade * 3));
                float reach = (1f + (bit % 4u) + (blade == blades / 2 ? 2f : 0f)) * u;
                float back = (1f + ((bit >> 2) % 3u)) * u;
                float px = x + (ax * at * u);
                float py = y + (ay * at * u);
                Blade(in t, px, py, ax, ay, ix, iy, -back, back + reach, 1.6f * u, s_tuft);
                Blade(in t, px, py, ax, ay, ix, iy, reach - (1.5f * u), 1.5f * u, 1.6f * u, s_tuftTip);
                at += 1.5f;
            }

            at += 2f + ((roll >> 5) % 4u);
        }
    }

    private static void Blade(
        in StructureSurface t,
        float x,
        float y,
        float ax,
        float ay,
        float ix,
        float iy,
        float from,
        float length,
        float thickness,
        ColorRgba color)
    {
        float x0 = x + (ix * from);
        float y0 = y + (iy * from);
        float x1 = x + (ix * (from + length)) + (ax * thickness);
        float y1 = y + (iy * (from + length)) + (ay * thickness);
        t.Rect(MathF.Min(x0, x1), MathF.Min(y0, y1), MathF.Abs(x1 - x0), MathF.Abs(y1 - y0), color);
    }
}
