// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures.Bakers;

/// <summary>
/// Bakes the pier of a lighthouse (ADR-210 D2): weathered planks across the way out, set in from the water so that the
/// posts that carry them stand proud at the edges, with the side of the deck and the legs seen from the south.
/// </summary>
internal static class PierBaker
{
    private static readonly ColorRgba s_water = new(0x0B, 0x22, 0x36, 90);
    private static readonly ColorRgba s_ripple = new(0xD6, 0xF0, 0xF4, 110);
    private static readonly ColorRgba s_ink = new(0x24, 0x1C, 0x1A);
    private static readonly ColorRgba s_gap = new(0x46, 0x34, 0x2A);
    private static readonly ColorRgba s_beam = new(0x6A, 0x4C, 0x36);
    private static readonly ColorRgba s_plank = new(0xB4, 0x93, 0x6C);
    private static readonly ColorRgba s_plankDark = new(0x9E, 0x7E, 0x5C);
    private static readonly ColorRgba s_plankLit = new(0xD2, 0xB6, 0x8E);
    private static readonly ColorRgba s_post = new(0x74, 0x54, 0x3A);
    private static readonly ColorRgba s_postTop = new(0xBA, 0x9A, 0x74);

    /// <summary>Bakes one tile.</summary>
    public static void Bake(in StructureSurface t, int wtx, int wty, float x, float y, float u, ChunkWorld2D world)
    {
        bool north = IsDeck(world, wtx, wty - 1);
        bool south = IsDeck(world, wtx, wty + 1);
        bool west = IsDeck(world, wtx - 1, wty);
        bool east = IsDeck(world, wtx + 1, wty);
        bool eastWest = RunsEastWest(world, wtx, wty);
        bool wet = WaterWading.IsWater(world.Ground.PeekTile(wtx, wty).Biome);
        uint h = TileVariation.TileHash(wtx, wty);

        // An open side is set in from the tile, so that water shows beside the planks.
        float left = west ? 0f : 3f;
        float right = east ? 32f : 29f;
        float top = north ? 0f : 3f;
        float bottom = south ? 32f : 22f;

        if (wet)
        {
            if (!south)
            {
                Box(in t, x, y, u, left + 2f, bottom, right - left, 10f, s_water);
            }

            if (!east)
            {
                Box(in t, x, y, u, right, top + 4f, 4f, bottom - top, s_water);
            }
        }

        Planks(in t, x, y, u, h, eastWest, new Edges(left, top, right, bottom, !north, !east, !south, !west));

        // The beam under the southern edge, and the legs it stands on in the water.
        if (!south)
        {
            Box(in t, x, y, u, left, bottom, right - left, 3f, s_beam);
            Box(in t, x, y, u, left, bottom + 3f, right - left, 1f, s_ink);
            if (wet)
            {
                float leg = !east ? right - 7f : 3f + left;
                Box(in t, x, y, u, leg - 1f, bottom + 3f, 7f, 8f, s_ink);
                Box(in t, x, y, u, leg, bottom + 3f, 5f, 7f, s_beam);
                Box(in t, x, y, u, leg, bottom + 3f, 2f, 7f, s_post);
                Box(in t, x, y, u, leg - 3f, bottom + 10f, 11f, 1.5f, s_ripple);
            }
        }

        if (!wet)
        {
            return;
        }

        // The posts stand on every other tile of a side, and at each corner of the pier.
        // A tile that has a corner post of its own gets no second one beside it.
        bool between = eastWest ? west && east : north && south;
        if (between && (eastWest ? (wtx & 1) == 0 : (wty & 1) == 0))
        {
            if (!west && !eastWest)
            {
                Post(in t, x, y, u, 0f, 10f);
            }

            if (!east && !eastWest)
            {
                Post(in t, x, y, u, 25f, 10f);
            }

            if (!north && eastWest)
            {
                Post(in t, x, y, u, 12f, -1f);
            }

            if (!south && eastWest)
            {
                Post(in t, x, y, u, 12f, bottom - 6f);
            }
        }

        if (!south && (!west || !east))
        {
            Post(in t, x, y, u, west ? 25f : 0f, bottom - 6f);
        }

        if (!north && (!west || !east))
        {
            Post(in t, x, y, u, west ? 25f : 0f, -1f);
        }
    }

    // The sides of the deck on one tile, and which of them are open to the water.
    private readonly record struct Edges(
        float Left, float Top, float Right, float Bottom, bool OpenTop, bool OpenRight, bool OpenBottom, bool OpenLeft);

    /// <summary>Gets whether the pier on a tile runs east and west: the longest run near it says so.</summary>
    internal static bool RunsEastWest(ChunkWorld2D world, int tx, int ty)
    {
        int across = 0;
        int down = 0;
        for (int step = -2; step <= 2; step++)
        {
            across = Math.Max(across, Run(world, tx, ty + step, 1, 0));
            down = Math.Max(down, Run(world, tx + step, ty, 0, 1));
        }

        return across > down;
    }

    private static int Run(ChunkWorld2D world, int tx, int ty, int dx, int dy)
    {
        if (!IsDeck(world, tx, ty))
        {
            return 0;
        }

        int count = 1;
        for (int step = 1; step <= 16 && IsDeck(world, tx + (dx * step), ty + (dy * step)); step++)
        {
            count++;
        }

        for (int step = 1; step <= 16 && IsDeck(world, tx - (dx * step), ty - (dy * step)); step++)
        {
            count++;
        }

        return count;
    }

    private static bool IsDeck(ChunkWorld2D world, int tx, int ty) =>
        (world.Buildings.TryGetStructure(tx, ty, out StructureTile s) && s.Type == StructureKind.PierDeck) ||
        (world.Records.TryGetRecord(tx, ty, out StructureRecord record) && record.FloorBeneath == StructureKind.PierDeck);

    // Four planks to a tile, one tone each, water seen between them. Where a side is open their ends are sawn unevenly.
    private static void Planks(in StructureSurface t, float x, float y, float u, uint h, bool eastWest, in Edges at)
    {
        for (int i = 0; i < 4; i++)
        {
            ColorRgba wood = TileVariation.VaryColor(((h >> i) & 1) == 0 ? s_plank : s_plankDark, h ^ (uint)(i * 37), 7);
            float from = i * 8f;
            float early = (h >> (i + 8)) & 1;
            float late = (h >> (i + 16)) & 1;
            if (eastWest)
            {
                float lx = MathF.Max(from, at.Left);
                float wide = MathF.Min(from + 7f, at.Right) - lx;
                float ly = at.Top + (at.OpenTop ? early * 2f : 0f);
                float high = at.Bottom - (at.OpenBottom ? late * 2f : 0f) - ly;
                Plank(in t, x, y, u, lx, ly, wide, high, wood);
                Box(in t, x, y, u, lx, ly, 1f, high, s_plankLit);
                Box(in t, x, y, u, lx + 2.5f, ly + 3f, 1.5f, 1.5f, s_gap);
                Box(in t, x, y, u, lx + 2.5f, ly + high - 4.5f, 1.5f, 1.5f, s_gap);
                Box(in t, x, y, u, lx + wide, at.Top + 2f, 1f, at.Bottom - at.Top - 4f, s_gap);
            }
            else
            {
                float ly = MathF.Max(from, at.Top);
                float high = MathF.Min(from + 7f, at.Bottom) - ly;
                float lx = at.Left + (at.OpenLeft ? early * 2f : 0f);
                float wide = at.Right - (at.OpenRight ? late * 2f : 0f) - lx;
                if (high <= 0f)
                {
                    continue; // past the sawn end of the deck: nothing, and no nails on the sand
                }

                Plank(in t, x, y, u, lx, ly, wide, high, wood);
                Box(in t, x, y, u, lx, ly, wide, 1f, s_plankLit);
                Box(in t, x, y, u, lx + 3f, ly + 2.5f, 1.5f, 1.5f, s_gap);
                Box(in t, x, y, u, lx + wide - 4.5f, ly + 2.5f, 1.5f, 1.5f, s_gap);
                Box(in t, x, y, u, at.Left + 2f, ly + high, at.Right - at.Left - 4f, 1f, s_gap);
            }
        }
    }

    private static void Plank(in StructureSurface t, float x, float y, float u, float px, float py, float w, float h, ColorRgba wood)
    {
        Box(in t, x, y, u, px - 0.5f, py - 0.5f, w + 1f, h + 1f, s_ink);
        Box(in t, x, y, u, px, py, w, h, wood);
    }

    private static void Post(in StructureSurface t, float x, float y, float u, float px, float py)
    {
        Box(in t, x, y, u, px, py, 7f, 10f, s_ink);
        Box(in t, x, y, u, px + 1f, py + 4f, 5f, 5f, s_post);
        Box(in t, x, y, u, px + 1f, py + 1f, 5f, 3f, s_postTop);
    }

    private static void Box(in StructureSurface t, float x, float y, float u, float px, float py, float w, float h, ColorRgba color) =>
        t.Rect(x + (px * u), y + (py * u), w * u, h * u, color);
}
