// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures.Bakers;

/// <summary>Bakes player bridges, turned by where their run leads.</summary>
internal static class BridgeBaker
{
    /// <summary>Bakes one tile of a bridge: planks across the run, rails over open water.</summary>
    public static void Bake(
        in StructureSurface t,
        int wtx,
        int wty,
        float x,
        float y,
        float s,
        float u,
        ChunkWorld2D world)
    {
        uint h = TileVariation.TileHash(wtx, wty);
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

                // The ends of the planks are not sawn alike: each stops a little short of an open side.
                float short1 = hasW ? 0f : ((h >> i) & 1) * 1.5f * u;
                float short2 = hasE ? 0f : ((h >> (i + 4)) & 1) * 1.5f * u;
                float from = leftX + short1;
                float wide = spanW - short1 - short2;
                t.Rect(from, py + (0.4f * u), wide, 6.8f * u, (i & 1) == 0 ? plankA : plankB);
                t.Rect(from, py + (0.4f * u), wide, 0.9f * u, plankHi);
                t.Rect(leftX, py + (7.2f * u), spanW, 0.8f * u, trim);
                t.Rect(x + (6f * u), py + (3f * u), 1.5f * u, 1.5f * u, trim);
                t.Rect(x + (24.5f * u), py + (3f * u), 1.5f * u, 1.5f * u, trim);
            }

            // One plank of the tile has split from an end.
            float crack = y + ((h >> 8) % 4 * 8f * u);
            t.Rect(x + (14f * u), crack + (1.5f * u), 1f * u, 3f * u, trim);
            t.Rect(x + (15f * u), crack + (4f * u), 1f * u, 3f * u, trim);

            if (!hasW)
            {
                RopeAlong(in t, x + (2f * u), y, u, upright: true, ends: !bridgeS);
            }

            if (!hasE)
            {
                RopeAlong(in t, x + (28f * u), y, u, upright: true, ends: !bridgeS);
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
                float short1 = hasN ? 0f : ((h >> i) & 1) * 1.5f * u;
                float short2 = hasS ? 0f : ((h >> (i + 4)) & 1) * 1.5f * u;
                float from = topY + short1;
                float high = spanH - short1 - short2;
                t.Rect(px + (0.4f * u), from, 6.8f * u, high, (i & 1) == 0 ? plankA : plankB);
                t.Rect(px + (0.4f * u), from, 0.9f * u, high, plankHi);
                t.Rect(px + (7.2f * u), topY, 0.8f * u, spanH, trim);
                t.Rect(px + (3f * u), y + (6f * u), 1.5f * u, 1.5f * u, trim);
                t.Rect(px + (3f * u), y + (24.5f * u), 1.5f * u, 1.5f * u, trim);
            }

            float crack = x + ((h >> 8) % 4 * 8f * u);
            t.Rect(crack + (1.5f * u), y + (14f * u), 3f * u, 1f * u, trim);
            t.Rect(crack + (4f * u), y + (15f * u), 3f * u, 1f * u, trim);

            if (!hasN)
            {
                RopeAlong(in t, x, y + (2f * u), u, upright: false, ends: !bridgeE);
            }

            if (!hasS)
            {
                RopeAlong(in t, x, y + (28f * u), u, upright: false, ends: !bridgeE);
            }
        }
    }

    // A rope rail along one side of the tile: a twisted line tied to a post at its upper or left end, and to a second one
    // where the run ends.
    private static void RopeAlong(in StructureSurface t, float x, float y, float u, bool upright, bool ends)
    {
        ColorRgba shadow = new(62, 40, 20, 255);
        ColorRgba rope = new(201, 174, 120, 255);
        ColorRgba post = new(118, 78, 42, 255);
        // Every edge lies on an even unit and a twist follows each two units of rope, so that they come out alike.
        float step = 2f * u;
        float length = 32f * u;
        t.Rect(upright ? x + step : x, upright ? y : y + step, upright ? step : length, upright ? length : step, shadow);
        t.Rect(x, y, upright ? step : length, upright ? length : step, rope);
        for (int twist = 0; twist < 8; twist++)
        {
            float along = ((twist * 4f) + 2f) * u;
            t.Rect(upright ? x : x + along, upright ? y + along : y, step, step, shadow);
        }

        for (int end = 0; end < (ends ? 2 : 1); end++)
        {
            float along = (end == 0 ? 0f : 26f) * u;
            float left = upright ? x - step : x + along;
            float top = upright ? y + along : y - step;
            t.Rect(left + step, top + step, 2f * step, 2f * step, shadow);
            t.Rect(left, top, 2f * step, 2f * step, post);
        }
    }
}
