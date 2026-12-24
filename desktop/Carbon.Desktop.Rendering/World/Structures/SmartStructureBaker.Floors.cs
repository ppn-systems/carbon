// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Desktop.Rendering.World.Terrain;

namespace Carbon.Desktop.Rendering.World.Structures;

internal static partial class SmartStructureBaker
{
    /// <summary>
    /// Bakes smart seamless floor tiles covering the full <c>32x32</c> tile area with zero grass gaps,
    /// deterministic plank/flagstone variation, exposed-edge trim, and directional bridge railings.
    /// </summary>
    public static void BakeFloor(
        ChunkMeshBuilder builder,
        int wtx,
        int wty,
        float x,
        float y,
        StructureKind floorType,
        ChunkWorld2D world,
        float s)
    {
        SurfaceTarget t = new(builder, null, 255);
        float u = s / 32f;
        uint h = TileHash(wtx, wty);

        if (floorType == StructureKind.WoodBridge)
        {
            BakeWoodBridge(in t, wtx, wty, x, y, s, u, h, world);
            return;
        }

        bool hasN = HasFloorContinuity(world, wtx, wty - 1);
        bool hasE = HasFloorContinuity(world, wtx + 1, wty);
        bool hasS = HasFloorContinuity(world, wtx, wty + 1);
        bool hasW = HasFloorContinuity(world, wtx - 1, wty);

        // Exposed drop shadows only outside the floored room perimeter
        if (!hasS)
        {
            t.Rect(x, y + s, s, 2.5f * u, new ColorRgba(0, 0, 0, 48));
        }

        if (!hasE)
        {
            t.Rect(x + s, y + (1f * u), 2f * u, s, new ColorRgba(0, 0, 0, 34));
        }

        if (floorType == StructureKind.StoneFloor)
        {
            BakeStoneFloorTiles(in t, wtx, wty, x, y, s, u, hasN, hasE, hasS, hasW, world);
        }
        else
        {
            BakeWoodPlankFloor(in t, wtx, wty, x, y, s, u, h, hasN, hasE, hasS, hasW, isDeck: floorType == StructureKind.PlankDeck);
        }
    }

    private static void BakeWoodPlankFloor(
        in SurfaceTarget t,
        int wtx,
        int wty,
        float x,
        float y,
        float s,
        float u,
        uint h,
        bool hasN,
        bool hasE,
        bool hasS,
        bool hasW,
        bool isDeck)
    {
        ColorRgba baseA = isDeck ? new ColorRgba(142, 108, 70, 255) : new ColorRgba(162, 126, 88, 255);
        ColorRgba baseB = isDeck ? new ColorRgba(126, 94, 60, 255) : new ColorRgba(148, 114, 78, 255);
        ColorRgba seam = isDeck ? new ColorRgba(34, 42, 36, 175) : new ColorRgba(58, 38, 22, 95);
        ColorRgba trim = isDeck ? new ColorRgba(92, 66, 40, 255) : new ColorRgba(112, 82, 52, 255);
        ColorRgba hi = new(255, 240, 215, 42);
        ColorRgba nail = new(65, 46, 28, 170);

        float plankH = s * 0.25f;
        for (int row = 0; row < 4; row++)
        {
            uint rowHash = TileHash((wtx * 5) + row, (wty * 7) + row);
            ColorRgba rowCol = VaryColor((row & 1) == 0 ? baseA : baseB, rowHash, 9);
            float py = y + (row * plankH);
            t.Rect(x, py, s, plankH, rowCol);
            t.Rect(x, py, s, 0.9f * u, hi);
            t.Rect(x, py + plankH - (1.0f * u), s, 1.0f * u, seam);

            // Deterministic staggered butt-joint per row so planks continue organically across tile borders
            if (((wtx + row) & 1) == 0 || isDeck)
            {
                float jointX = (4f + ((rowHash >> 5) % 24U)) * u;
                t.Rect(x + jointX, py, 1.0f * u, plankH, seam);
                t.Rect(x + MathF.Max(2f * u, jointX - (2.5f * u)), py + (plankH * 0.45f), 1.4f * u, 1.4f * u, nail);
            }
        }

        // Perimeter border trim only where floor meets open ground/water
        float edge = 2.2f * u;
        if (!hasN)
        {
            t.Rect(x, y, s, edge, trim);
            t.Rect(x, y, s, 1.1f * u, hi);
        }

        if (!hasS)
        {
            t.Rect(x, y + s - edge, s, edge, trim);
        }

        if (!hasW)
        {
            t.Rect(x, y, edge, s, trim);
        }

        if (!hasE)
        {
            t.Rect(x + s - edge, y, edge, s, trim);
        }

        if (isDeck && (!hasN || !hasS || !hasW || !hasE))
        {
            if (!hasN && !hasW)
            {
                t.Rect(x, y, 3.5f * u, 3.5f * u, seam);
            }

            if (!hasN && !hasE)
            {
                t.Rect(x + s - (3.5f * u), y, 3.5f * u, 3.5f * u, seam);
            }
        }

        _ = h;
    }

    // Paving: cells of 16 units are grouped into slabs of 1x1, 2x1 and 2x2 cells inside blocks of 2x2 tiles (4x4 cells).
    // Every other row of blocks is shifted by a tile, so the block edges never line up into a grid. A slab is a pure
    // function of world cells, so tiles and chunks bake their own part of it and always agree.
    private const int BlockCells = 4;

    private static readonly ColorRgba s_stone = new(142, 147, 156, 255); // #8E939C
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
    internal readonly record struct Slab(int X, int Y, int Width, int Height, uint Hash);

    /// <summary>Gets the slab that covers the world cell (<paramref name="cellX"/>, <paramref name="cellY"/>).</summary>
    internal static Slab SlabAt(int cellX, int cellY)
    {
        int blockY = FloorDiv(cellY, BlockCells);
        int shift = (blockY & 1) * (BlockCells / 2);
        int blockX = FloorDiv(cellX + shift, BlockCells);
        int originX = (blockX * BlockCells) - shift;
        int originY = blockY * BlockCells;
        int localX = cellX - originX;
        int localY = cellY - originY;

        int taken = 0; // one bit per cell of the block
        for (int y = 0; y < BlockCells; y++)
        {
            for (int x = 0; x < BlockCells; x++)
            {
                if ((taken & (1 << ((y * BlockCells) + x))) != 0)
                {
                    continue;
                }

                uint hash = TileHash(originX + x, originY + y);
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
                    return new Slab(originX + x, originY + y, width, height, hash);
                }
            }
        }

        throw new InvalidOperationException("every cell of a block belongs to a slab");
    }

    private static int FloorDiv(int value, int by) => (value >= 0 ? value : value - by + 1) / by;

    private static void BakeStoneFloorTiles(
        in SurfaceTarget t,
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
                t.Rect(px, py, w, h, SlabColor(slab.Hash));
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

                if (slab.X == cx && slab.Y == cy)
                {
                    BakeSlabWear(in t, px, py, u, slab, world.PeekTileAtWorld(wtx, wty).Biome);
                }
            }
        }

        BakePavingEdge(in t, wtx, wty, x, y, s, u, hasN, hasE, hasS, hasW, world);
    }

    private static ColorRgba SlabColor(uint hash)
    {
        float value = ((hash >> 8) % 4u) switch
        {
            0u => 0.92f,
            1u => 0.97f,
            2u => 1.0f,
            _ => 1.05f,
        };
        return new ColorRgba(
            (byte)Math.Min(255f, s_stone.R * value),
            (byte)Math.Min(255f, s_stone.G * value),
            (byte)Math.Min(255f, s_stone.B * value),
            255);
    }

    // A crack on 6 % of the slabs, and moss where the ground is green (5 %) or wet (18 %), inside the slab's first cell.
    private static void BakeSlabWear(in SurfaceTarget t, float px, float py, float u, in Slab slab, BiomeKind ground)
    {
        uint moss = ground == BiomeKind.MistySwamp ? 18u : IsGreen(ground) ? 5u : 0u;
        uint roll = (slab.Hash >> 12) % 100u;
        if (roll < 6u)
        {
            float lean = ((slab.Hash >> 25) & 1u) == 0 ? 2f * u : -2f * u;
            float cx = px + ((6f + ((slab.Hash >> 20) % 4u)) * u);
            float cy = py + ((2f + ((slab.Hash >> 23) % 3u)) * u);
            for (int step = 0; step < 3; step++)
            {
                float sx = cx + (step * lean);
                float sy = cy + (step * 3f * u);
                t.Rect(sx, sy, 1.2f * u, 3.6f * u, s_crack);
                t.Rect(sx + (lean > 0f ? u : -u), sy + (2.6f * u), 1.4f * u, u, s_crack);
            }
        }
        else if (roll < 6u + moss)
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
        in SurfaceTarget t,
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
            BakeTufts(in t, TileHash(wtx, wty * 4), x, y, s, u, 1f, 0f, 0f, 1f);
        }

        if (!hasS && IsGrass(world, wtx, wty + 1))
        {
            BakeTufts(in t, TileHash(wtx, (wty * 4) + 1), x, y + s, s, u, 1f, 0f, 0f, -1f);
        }

        if (!hasW && IsGrass(world, wtx - 1, wty))
        {
            BakeTufts(in t, TileHash(wtx, (wty * 4) + 2), x, y, s, u, 0f, 1f, 1f, 0f);
        }

        if (!hasE && IsGrass(world, wtx + 1, wty))
        {
            BakeTufts(in t, TileHash(wtx, (wty * 4) + 3), x + s, y, s, u, 0f, 1f, -1f, 0f);
        }
    }

    private static bool IsGreen(BiomeKind biome) => biome is
        BiomeKind.LushPlains or BiomeKind.AncientForest or BiomeKind.BlossomWoods or BiomeKind.TropicalJungle or
        BiomeKind.MistySwamp or BiomeKind.Savanna;

    private static bool IsGrass(ChunkWorld2D world, int tx, int ty) => IsGreen(world.PeekTileAtWorld(tx, ty).Biome);

    // Grass in clumps along an edge that starts at (x, y) and runs along (ax, ay); (ix, iy) points into the paving.
    // Bare curb of 2 to 5 units, or a longer stretch now and then, then blades of uneven length that reach both over
    // the slab and back over the ground.
    private static void BakeTufts(in SurfaceTarget t, uint hash, float x, float y, float s, float u, float ax, float ay, float ix, float iy)
    {
        float end = s / u;
        float at = hash % 4u;
        for (int i = 0; at < end - 3f; i++)
        {
            uint roll = TileHash((int)(hash >> 3), i);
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
        in SurfaceTarget t,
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

    private static bool IsBridgeTile(ChunkWorld2D world, int tx, int ty)
    {
        if (world.Buildings.TryGetStructure(tx, ty, out StructureTile s) &&
            !s.IsDestroyed &&
            s.Type == StructureKind.WoodBridge)
        {
            return true;
        }

        return world.Construction.TryGetRecord(tx, ty, out StructureRecord rec) &&
               rec.FloorBeneath == StructureKind.WoodBridge;
    }

    private static bool IsBridgeApproach(ChunkWorld2D world, int tx, int ty)
    {
        if (HasFloorContinuity(world, tx, ty))
        {
            return true;
        }

        MapTile tile = world.PeekTileAtWorld(tx, ty);
        return !TerrainSurface.IsWater(tile.Biome) && tile.Biome != BiomeKind.SkyAbyss;
    }

    private static int CountBridgeSpan(ChunkWorld2D world, int tx, int ty, int dx, int dy)
    {
        int count = 0;
        for (int step = 1; step <= 16; step++)
        {
            if (!IsBridgeTile(world, tx + (dx * step), ty + (dy * step)))
            {
                break;
            }

            count++;
        }

        return count;
    }

    private static void BakeWoodBridge(
        in SurfaceTarget t,
        int wtx,
        int wty,
        float x,
        float y,
        float s,
        float u,
        uint h,
        ChunkWorld2D world)
    {
        bool bridgeN = IsBridgeTile(world, wtx, wty - 1);
        bool bridgeS = IsBridgeTile(world, wtx, wty + 1);
        bool bridgeE = IsBridgeTile(world, wtx + 1, wty);
        bool bridgeW = IsBridgeTile(world, wtx - 1, wty);

        bool hasN = HasBridgeOrFloor(world, wtx, wty - 1);
        bool hasS = HasBridgeOrFloor(world, wtx, wty + 1);
        bool hasE = HasBridgeOrFloor(world, wtx + 1, wty);
        bool hasW = HasBridgeOrFloor(world, wtx - 1, wty);

        int distN = CountBridgeSpan(world, wtx, wty, 0, -1);
        int distS = CountBridgeSpan(world, wtx, wty, 0, 1);
        int distW = CountBridgeSpan(world, wtx, wty, -1, 0);
        int distE = CountBridgeSpan(world, wtx, wty, 1, 0);

        int nsApproach = (IsBridgeApproach(world, wtx, wty - distN - 1) ? 1 : 0) +
                         (IsBridgeApproach(world, wtx, wty + distS + 1) ? 1 : 0);
        int ewApproach = (IsBridgeApproach(world, wtx - distW - 1, wty) ? 1 : 0) +
                         (IsBridgeApproach(world, wtx + distE + 1, wty) ? 1 : 0);

        int spanNS = distN + distS;
        int spanEW = distW + distE;
        bool verticalRun = nsApproach != ewApproach
            ? nsApproach > ewApproach
            : (spanNS != spanEW
                ? spanNS > spanEW
                : (hasN || hasS) && !(hasE && hasW));

        ColorRgba waterShadow = new(0, 0, 0, 48);
        ColorRgba beam = new(96, 64, 34, 255);
        ColorRgba plankA = VaryColor(new ColorRgba(174, 128, 76, 255), h, 8);
        ColorRgba plankB = VaryColor(new ColorRgba(152, 108, 62, 255), h ^ 0x51U, 8);
        ColorRgba plankHi = new(255, 240, 215, 34);
        ColorRgba rail = new(118, 78, 42, 255);
        ColorRgba trim = new(62, 40, 20, 255);

        if (verticalRun)
        {
            float leftX = bridgeW ? x : x + (2f * u);
            float rightX = bridgeE ? x + s : x + s - (2f * u);
            float spanW = rightX - leftX;
            if (!bridgeS)
            {
                t.Rect(leftX, y + s, spanW, 2.8f * u, waterShadow);
            }

            if (!bridgeE)
            {
                t.Rect(rightX, y, 2.2f * u, s, waterShadow);
            }

            t.Rect(leftX, y, spanW, s, beam);
            for (int i = 0; i < 4; i++)
            {
                float py = y + (i * 8f * u);
                t.Rect(leftX, py + (0.4f * u), spanW, 6.8f * u, (i & 1) == 0 ? plankA : plankB);
                t.Rect(leftX, py + (0.4f * u), spanW, 0.9f * u, plankHi);
                t.Rect(leftX, py + (7.2f * u), spanW, 0.8f * u, trim);
            }

            if (!hasW)
            {
                t.Rect(x + (1f * u), y, 3f * u, s, rail);
                t.Rect(x + (1f * u), y + (2f * u), 3.4f * u, 3.4f * u, trim);
                t.Rect(x + (1f * u), y + (26f * u), 3.4f * u, 3.4f * u, trim);
            }

            if (!hasE)
            {
                t.Rect(x + (28f * u), y, 3f * u, s, rail);
                t.Rect(x + (27.6f * u), y + (2f * u), 3.4f * u, 3.4f * u, trim);
                t.Rect(x + (27.6f * u), y + (26f * u), 3.4f * u, 3.4f * u, trim);
            }
        }
        else
        {
            float topY = bridgeN ? y : y + (2f * u);
            float botY = bridgeS ? y + s : y + s - (2f * u);
            float spanH = botY - topY;
            if (!bridgeS)
            {
                t.Rect(x, botY, s, 2.8f * u, waterShadow);
            }

            if (!bridgeE)
            {
                t.Rect(x + s, topY, 2.2f * u, spanH, waterShadow);
            }

            t.Rect(x, topY, s, spanH, beam);
            for (int i = 0; i < 4; i++)
            {
                float px = x + (i * 8f * u);
                t.Rect(px + (0.4f * u), topY, 6.8f * u, spanH, (i & 1) == 0 ? plankA : plankB);
                t.Rect(px + (0.4f * u), topY, 0.9f * u, spanH, plankHi);
                t.Rect(px + (7.2f * u), topY, 0.8f * u, spanH, trim);
            }

            if (!hasN)
            {
                t.Rect(x, y + (1f * u), s, 3f * u, rail);
                t.Rect(x + (2f * u), y + (1f * u), 3.4f * u, 3.4f * u, trim);
                t.Rect(x + (26f * u), y + (1f * u), 3.4f * u, 3.4f * u, trim);
            }

            if (!hasS)
            {
                t.Rect(x, y + (28f * u), s, 3f * u, rail);
                t.Rect(x + (2f * u), y + (27.6f * u), 3.4f * u, 3.4f * u, trim);
                t.Rect(x + (26f * u), y + (27.6f * u), 3.4f * u, 3.4f * u, trim);
            }
        }
    }
}
