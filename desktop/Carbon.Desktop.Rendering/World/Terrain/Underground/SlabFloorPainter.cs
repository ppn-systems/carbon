// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>
/// Laid stone: the worn slabs of the crypt with their moss, their missing ones and the border cut round the hall, the
/// large dark slabs of a rift room and the clean ones of the tower.
/// </summary>
internal static class SlabFloorPainter
{
    private const uint SlabSalt = 37u;
    private const uint WearSalt = 41u;
    private static readonly ColorRgba s_moss = new(0x35, 0x52, 0x44);
    private static readonly ColorRgba s_mossLit = new(0x46, 0x68, 0x52);

    /// <summary>Paints the floor tile of <paramref name="canvas"/>.</summary>
    public static void Paint(
        in TileCanvas canvas, in RockNeighbourhood around, UndergroundPlace place, in FloorStyle style)
    {
        // The crypt is paved in single tiles; an arena in slabs two tiles wide, a rift's offset like broken ground.
        int wide = place == UndergroundPlace.Crypt ? 1 : 2;
        int deep = place == UndergroundPlace.TowerArena ? 2 : 1;
        int row = (int)MathF.Floor(canvas.TileY / (float)deep);
        int shift = place == UndergroundPlace.TowerArena ? 0 : row & 1;
        int column = (int)MathF.Floor((canvas.TileX + shift) / (float)wide);
        float left = ((column * wide) - shift) * TileCanvas.Side;
        float top = row * deep * TileCanvas.Side;
        uint draw = CellHash.Of(column, row, SlabSalt);

        if (place == UndergroundPlace.Crypt && draw % 41u == 0u)
        {
            Missing(in canvas, in style);
        }
        else
        {
            canvas.Local(0f, 0f, TileCanvas.Side, TileCanvas.Side, (draw & 1u) == 0u ? style.Tone : style.ToneOther);
            float right = left + (wide * TileCanvas.Side);
            float bottom = top + (deep * TileCanvas.Side);
            canvas.Fill(left, top, right, top + 1.5f, style.Joint);
            canvas.Fill(left, top, left + 1.5f, bottom, style.Joint);
            canvas.Fill(left + 1.5f, top + 1.5f, right, top + 3f, style.Lit);
            if ((draw >> 6) % 9u == 0u)
            {
                Wear(in canvas, in style);
            }
        }

        if (place == UndergroundPlace.Crypt)
        {
            Moss(in canvas, in around);
            Border(in canvas, in around, in style);
        }
    }

    private static void Missing(in TileCanvas canvas, in FloorStyle style)
    {
        canvas.Local(0f, 0f, TileCanvas.Side, TileCanvas.Side, style.Joint);
        canvas.Local(0f, 0f, TileCanvas.Side, 4.5f, style.Dark);
        canvas.Local(6f, 12f, 7.5f, 4.5f, style.ToneOther);
        canvas.Local(6f, 12f, 6f, 1.5f, style.Lit);
        canvas.Local(19.5f, 21f, 6f, 4.5f, style.ToneOther);
        canvas.Local(19.5f, 21f, 4.5f, 1.5f, style.Lit);
    }

    // A chip out of the stone: a dark flake with the light caught on its lower edge.
    private static void Wear(in TileCanvas canvas, in FloorStyle style)
    {
        uint draw = CellHash.Of(canvas.TileX, canvas.TileY, WearSalt);
        float x = 3f * (2 + (draw % 5u));
        float y = 3f * (2 + ((draw >> 4) % 5u));
        canvas.Local(x, y, 4.5f, 3f, style.Joint);
        canvas.Local(x + 4.5f, y + 1.5f, 1.5f, 1.5f, style.Joint);
        canvas.Local(x, y + 3f, 4.5f, 1.5f, style.Lit);
        canvas.Local(x + 9f, y + 6f, 1.5f, 1.5f, style.Joint);
    }

    // Moss creeps in from the damp at the foot of the walls.
    private static void Moss(in TileCanvas canvas, in RockNeighbourhood around)
    {
        uint draw = CellHash.Of(canvas.TileX, canvas.TileY, WearSalt + 1u);
        if (draw % 3u != 0u || around.Depth() > 1)
        {
            return;
        }

        float x = 3f * ((draw >> 4) % 7u);
        float y = 3f * (1 + ((draw >> 8) % 7u));
        canvas.Local(x, y, 9f, 4.5f, s_moss);
        canvas.Local(x + 3f, y - 1.5f, 4.5f, 1.5f, s_mossLit);
        canvas.Local(x + 9f, y + 3f, 3f, 3f, s_moss);
        canvas.Local(x + 1.5f, y + 1.5f, 3f, 1.5f, s_mossLit);
    }

    // A band cut into the floor one tile in from the walls.
    private static void Border(in TileCanvas canvas, in RockNeighbourhood around, in FloorStyle style)
    {
        for (int side = 0; side < 4; side++)
        {
            (int dx, int dy) = side switch { 0 => (0, -1), 1 => (1, 0), 2 => (0, 1), _ => (-1, 0) };
            if (around.Rock(dx, dy) || !around.Rock(dx * 2, dy * 2))
            {
                continue;
            }

            float x = dx > 0 ? TileCanvas.Side - 9f : (dx < 0 ? 4.5f : 0f);
            float y = dy > 0 ? TileCanvas.Side - 9f : (dy < 0 ? 4.5f : 0f);
            float width = dx == 0 ? TileCanvas.Side : 4.5f;
            float height = dy == 0 ? TileCanvas.Side : 4.5f;
            canvas.Local(x, y, width, height, style.Joint);
            canvas.Local(x, y, dx == 0 ? width : 1.5f, dy == 0 ? height : 1.5f, style.Lit);
        }
    }
}
