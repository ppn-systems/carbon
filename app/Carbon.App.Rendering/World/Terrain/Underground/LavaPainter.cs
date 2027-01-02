// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Rendering.World.Terrain.Underground;

/// <summary>
/// The still bed of molten rock, the same wherever a tile is baked from: dark plates of cooling skin with the bright melt
/// showing in the cracks between them and in open pools, and where it meets ground a black crust, broken along a bright
/// seam that warns (ADR-227 D8). The plates lie where they are in the world, so they cross tiles and show no grid.
/// </summary>
internal static class LavaPainter
{
    private const float Cell = 2f;
    private const int Cells = (int)(TileCanvas.Side / Cell);
    private const float PlateSpan = 26f;
    private const float CrackWidth = 1.4f;
    private const float HeatWidth = 5f;
    private const float OpenShare = 0.16f;
    private const uint PlaceXSalt = 53u;
    private const uint PlaceYSalt = 54u;
    private const uint SkinSalt = 55u;
    private const int CrustSalt = 211;

    private static readonly ColorRgba s_open = new(0xFF, 0x8A, 0x14, 255);
    private static readonly ColorRgba s_heat = new(0xC8, 0x42, 0x0C, 255);
    private static readonly ColorRgba s_plate = new(0x6E, 0x1C, 0x0C, 255);
    private static readonly ColorRgba s_plateDark = new(0x4A, 0x12, 0x0A, 255);
    private static readonly ColorRgba s_crust = new(0x16, 0x0A, 0x0A, 255);
    private static readonly ColorRgba s_crustLit = new(0x5A, 0x24, 0x16, 255);
    private static readonly ColorRgba s_seam = new(0xFF, 0xD2, 0x52, 255);

    /// <summary>Paints the lava tile of <paramref name="canvas"/>.</summary>
    public static void Paint(in TileCanvas canvas, in RockNeighbourhood around)
    {
        PaintSkin(in canvas);
        PaintCrust(in canvas, in around);
    }

    // Row by row, each stretch of one colour as one rectangle.
    private static void PaintSkin(in TileCanvas canvas)
    {
        for (int cy = 0; cy < Cells; cy++)
        {
            float y = (canvas.TileY * TileCanvas.Side) + (cy * Cell) + (Cell * 0.5f);
            int from = 0;
            ColorRgba run = SkinAt((canvas.TileX * TileCanvas.Side) + (Cell * 0.5f), y);
            for (int cx = 1; cx <= Cells; cx++)
            {
                ColorRgba next = cx < Cells ? SkinAt((canvas.TileX * TileCanvas.Side) + (cx * Cell) + (Cell * 0.5f), y) : default;
                if (cx < Cells && next.Equals(run))
                {
                    continue;
                }

                canvas.Local(from * Cell, cy * Cell, (cx - from) * Cell, Cell, run);
                from = cx;
                run = next;
            }
        }
    }

    // The plate a point is on is the one whose middle is nearest; the crack runs where the next one is about as near.
    private static ColorRgba SkinAt(float x, float y)
    {
        // The point is pushed about before it is looked up, so no crack runs straight.
        float bentX = x + (4f * MathF.Sin((y * 0.17f) + (x * 0.05f))) + (2f * MathF.Sin(y * 0.43f));
        float bentY = y + (4f * MathF.Sin((x * 0.15f) - (y * 0.04f))) + (2f * MathF.Sin(x * 0.39f));
        x = bentX;
        y = bentY;
        int gx = (int)MathF.Floor(x / PlateSpan);
        int gy = (int)MathF.Floor(y / PlateSpan);
        float nearest = float.MaxValue;
        float second = float.MaxValue;
        int plate = 0;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int place = ((gy + dy) * 7919) + gx + dx;
                float px = (gx + dx + 0.1f + (0.8f * AmbientAnimator.Hash01(PlaceXSalt, place))) * PlateSpan;
                float py = (gy + dy + 0.1f + (0.8f * AmbientAnimator.Hash01(PlaceYSalt, place))) * PlateSpan;
                float distance = MathF.Sqrt(((px - x) * (px - x)) + ((py - y) * (py - y)));
                if (distance < nearest)
                {
                    second = nearest;
                    nearest = distance;
                    plate = place;
                }
                else if (distance < second)
                {
                    second = distance;
                }
            }
        }

        float gap = second - nearest;
        if (gap < CrackWidth)
        {
            return s_seam;
        }

        float skin = AmbientAnimator.Hash01(SkinSalt, plate);
        if (gap < HeatWidth)
        {
            return s_heat;
        }

        // Slow waves across the lake: where they run high the skin has broken up, where low it has cooled into rafts.
        float heat = (MathF.Sin((x * 0.021f) + (2f * MathF.Sin(y * 0.013f))) + MathF.Sin((y * 0.017f) - (x * 0.008f))) * 0.5f;
        if (heat > 0.45f)
        {
            return skin < 0.55f ? s_open : s_heat;
        }

        if (heat < -0.4f)
        {
            return s_plateDark;
        }

        return skin < OpenShare ? s_open : skin < 0.6f ? s_plate : s_plateDark;
    }

    // The crust lies on the sides and the corners that are not lava. It is ragged, and drawn cell by cell.
    private static void PaintCrust(in TileCanvas canvas, in RockNeighbourhood around)
    {
        bool north = !around.Lava(0, -1);
        bool south = !around.Lava(0, 1);
        bool west = !around.Lava(-1, 0);
        bool east = !around.Lava(1, 0);
        bool northWest = !around.Lava(-1, -1);
        bool northEast = !around.Lava(1, -1);
        bool southWest = !around.Lava(-1, 1);
        bool southEast = !around.Lava(1, 1);
        if (!(north || south || west || east || northWest || northEast || southWest || southEast))
        {
            return;
        }

        Span<int> along = stackalloc int[Cells];
        Span<int> down = stackalloc int[Cells];
        RaggedEdge.Fill(along, CrustSalt + (canvas.TileX * 31) + canvas.TileY, 3, 5);
        RaggedEdge.Fill(down, CrustSalt + (canvas.TileY * 37) + canvas.TileX, 3, 5);
        for (int cy = 0; cy < Cells; cy++)
        {
            for (int cx = 0; cx < Cells; cx++)
            {
                // How many cells the crust still reaches past this one, from whichever shore is nearest; none below one.
                int deep = 0;
                Reach(north, along[cx] - cy, ref deep);
                Reach(south, along[cx] - (Cells - 1 - cy), ref deep);
                Reach(west, down[cy] - cx, ref deep);
                Reach(east, down[cy] - (Cells - 1 - cx), ref deep);
                Reach(northWest, 3 - Math.Max(cx, cy), ref deep);
                Reach(northEast, 3 - Math.Max(Cells - 1 - cx, cy), ref deep);
                Reach(southWest, 3 - Math.Max(cx, Cells - 1 - cy), ref deep);
                Reach(southEast, 3 - Math.Max(Cells - 1 - cx, Cells - 1 - cy), ref deep);

                // A shore turns a corner on a round: the cells two shores both reach are crust.
                if ((north || south) && (west || east))
                {
                    int fromSide = Math.Min(north ? cy : Cells, south ? Cells - 1 - cy : Cells);
                    int fromEnd = Math.Min(west ? cx : Cells, east ? Cells - 1 - cx : Cells);
                    Reach(true, 8 - fromSide - fromEnd, ref deep);
                }

                if (deep <= 0)
                {
                    continue;
                }

                ColorRgba color = deep == 1 ? s_seam : deep == 2 ? s_crustLit : s_crust;
                canvas.Local(cx * Cell, cy * Cell, Cell, Cell, color);
            }
        }
    }

    private static void Reach(bool shore, int cells, ref int deep)
    {
        if (shore && cells > deep)
        {
            deep = cells;
        }
    }
}
