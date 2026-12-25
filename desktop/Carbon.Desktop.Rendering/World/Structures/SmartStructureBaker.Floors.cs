// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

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
        StructureSurface t = new(builder, null, 255);
        float u = s / 32f;
        uint h = TileVariation.TileHash(wtx, wty);

        if (floorType == StructureKind.WoodBridge)
        {
            BakeWoodBridge(in t, wtx, wty, x, y, s, u, h, world);
            return;
        }

        bool hasN = StructureNeighbours.HasFloorContinuity(world, wtx, wty - 1);
        bool hasE = StructureNeighbours.HasFloorContinuity(world, wtx + 1, wty);
        bool hasS = StructureNeighbours.HasFloorContinuity(world, wtx, wty + 1);
        bool hasW = StructureNeighbours.HasFloorContinuity(world, wtx - 1, wty);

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
            PavingBaker.Bake(in t, wtx, wty, x, y, s, u, hasN, hasE, hasS, hasW, world);
        }
        else
        {
            PlankFloorBaker.Bake(in t, wtx, wty, x, y, s, u, hasN, hasE, hasS, hasW, isDeck: floorType == StructureKind.PlankDeck);
        }
    }

    private static void BakeWoodBridge(
        in StructureSurface t,
        int wtx,
        int wty,
        float x,
        float y,
        float s,
        float u,
        uint h,
        ChunkWorld2D world)
    {
        bool bridgeN = StructureNeighbours.IsBridgeTile(world, wtx, wty - 1);
        bool bridgeS = StructureNeighbours.IsBridgeTile(world, wtx, wty + 1);
        bool bridgeE = StructureNeighbours.IsBridgeTile(world, wtx + 1, wty);
        bool bridgeW = StructureNeighbours.IsBridgeTile(world, wtx - 1, wty);

        bool hasN = StructureNeighbours.HasBridgeOrFloor(world, wtx, wty - 1);
        bool hasS = StructureNeighbours.HasBridgeOrFloor(world, wtx, wty + 1);
        bool hasE = StructureNeighbours.HasBridgeOrFloor(world, wtx + 1, wty);
        bool hasW = StructureNeighbours.HasBridgeOrFloor(world, wtx - 1, wty);

        int distN = StructureNeighbours.CountBridgeSpan(world, wtx, wty, 0, -1);
        int distS = StructureNeighbours.CountBridgeSpan(world, wtx, wty, 0, 1);
        int distW = StructureNeighbours.CountBridgeSpan(world, wtx, wty, -1, 0);
        int distE = StructureNeighbours.CountBridgeSpan(world, wtx, wty, 1, 0);

        int nsApproach = (StructureNeighbours.IsBridgeApproach(world, wtx, wty - distN - 1) ? 1 : 0) +
                         (StructureNeighbours.IsBridgeApproach(world, wtx, wty + distS + 1) ? 1 : 0);
        int ewApproach = (StructureNeighbours.IsBridgeApproach(world, wtx - distW - 1, wty) ? 1 : 0) +
                         (StructureNeighbours.IsBridgeApproach(world, wtx + distE + 1, wty) ? 1 : 0);

        int spanNS = distN + distS;
        int spanEW = distW + distE;
        bool verticalRun = nsApproach != ewApproach
            ? nsApproach > ewApproach
            : (spanNS != spanEW
                ? spanNS > spanEW
                : (hasN || hasS) && !(hasE && hasW));

        ColorRgba waterShadow = new(0, 0, 0, 48);
        ColorRgba beam = new(96, 64, 34, 255);
        ColorRgba plankA = TileVariation.VaryColor(new ColorRgba(174, 128, 76, 255), h, 8);
        ColorRgba plankB = TileVariation.VaryColor(new ColorRgba(152, 108, 62, 255), h ^ 0x51U, 8);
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
