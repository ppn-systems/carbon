// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
            BakeStoneFloorTiles(in t, wtx, wty, x, y, s, u, h, hasN, hasE, hasS, hasW);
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

    private static void BakeStoneFloorTiles(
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
        bool hasW)
    {
        ColorRgba mortar = new(110, 115, 124, 255);
        ColorRgba stoneBase = new(144, 149, 158, 255);
        ColorRgba hi = new(255, 255, 255, 42);
        ColorRgba curb = new(118, 124, 134, 255);

        t.Rect(x, y, s, s, mortar);

        float rowH = 15f * u;
        float colW = 15f * u;
        bool stagger = (wty & 1) != 0;

        for (int r = 0; r < 2; r++)
        {
            float py = y + (0.5f * u) + (r * 16f * u);
            float offset = (r == 1 ^ stagger) ? 5f * u : 0f;
            for (int c = 0; c < 2; c++)
            {
                uint cellHash = TileHash((wtx * 2) + c, (wty * 2) + r);
                ColorRgba slab = VaryColor(stoneBase, cellHash ^ (h & 0xFFU), 12);
                float px = x + (0.5f * u) + (c * 16f * u) + (c == 0 ? offset * 0.25f : 0f);
                float w = c == 0 ? colW + (offset * 0.25f) : s - ((c * 16f * u) + (1f * u));
                t.Rect(px, py, MathF.Min(w, s - (px - x) - (0.5f * u)), rowH, slab);
                t.Rect(px + (1f * u), py + (1f * u), MathF.Max(2f, w - (3f * u)), 1.1f * u, hi);
            }
        }

        float edge = 2.2f * u;
        if (!hasN)
        {
            t.Rect(x, y, s, edge, curb);
            t.Rect(x, y, s, 1.1f * u, hi);
        }

        if (!hasS)
        {
            t.Rect(x, y + s - edge, s, edge, curb);
        }

        if (!hasW)
        {
            t.Rect(x, y, edge, s, curb);
        }

        if (!hasE)
        {
            t.Rect(x + s - edge, y, edge, s, curb);
        }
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
