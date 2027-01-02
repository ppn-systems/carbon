// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Rendering.World.Terrain.Underground;

/// <summary>
/// The still bed of molten rock, the same wherever a tile is baked from: a dull red glow under slabs of cooling skin, and
/// where it meets ground a black crust, broken along a bright seam that warns (ADR-227 D8).
/// </summary>
internal static class LavaPainter
{
    private const float Cell = 2f;
    private const int Cells = (int)(TileCanvas.Side / Cell);
    private const uint SkinSalt = 53u;
    private const int CrustSalt = 211;

    private static readonly ColorRgba s_bed = new(0xD4, 0x4A, 0x12, 255);
    private static readonly ColorRgba s_warm = new(0xEE, 0x72, 0x18, 255);
    private static readonly ColorRgba s_skin = new(0x8E, 0x26, 0x12, 255);
    private static readonly ColorRgba s_skinDark = new(0x66, 0x1A, 0x10, 255);
    private static readonly ColorRgba s_crust = new(0x26, 0x12, 0x10, 255);
    private static readonly ColorRgba s_crustLit = new(0x52, 0x24, 0x18, 255);
    private static readonly ColorRgba s_seam = new(0xFF, 0xC8, 0x4A, 255);

    /// <summary>Paints the lava tile of <paramref name="canvas"/>.</summary>
    public static void Paint(in TileCanvas canvas, in RockNeighbourhood around)
    {
        canvas.Local(0f, 0f, TileCanvas.Side, TileCanvas.Side, s_bed);
        PaintSkin(in canvas);
        PaintCrust(in canvas, in around);
    }

    // One slab to a quarter of the tile, its corners knocked off, and a fleck of the brighter melt here and there.
    private static void PaintSkin(in TileCanvas canvas)
    {
        for (int row = 0; row < 2; row++)
        {
            for (int column = 0; column < 2; column++)
            {
                int place = (((canvas.TileY * 2) + row) * 7919) + (canvas.TileX * 2) + column;
                float share = AmbientAnimator.Hash01(SkinSalt, place);
                float x = (column * 16f) + (2f * MathF.Floor(AmbientAnimator.Hash01(SkinSalt + 1u, place) * 3f));
                float y = (row * 16f) + (2f * MathF.Floor(AmbientAnimator.Hash01(SkinSalt + 2u, place) * 3f));
                if (share < 0.46f)
                {
                    ColorRgba skin = share < 0.2f ? s_skinDark : s_skin;
                    canvas.Local(x + 2f, y, 6f, 2f, skin);
                    canvas.Local(x, y + 2f, 10f, 4f, skin);
                    canvas.Local(x + 2f, y + 6f, 8f, 2f, skin);
                }
                else if (share > 0.74f)
                {
                    canvas.Local(x + 2f, y + 2f, 6f, 2f, s_warm);
                    canvas.Local(x + 4f, y + 4f, 6f, 2f, s_warm);
                }
            }
        }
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
        RaggedEdge.Fill(along, CrustSalt + (canvas.TileX * 31) + canvas.TileY, 2, 4);
        RaggedEdge.Fill(down, CrustSalt + (canvas.TileY * 37) + canvas.TileX, 2, 4);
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
