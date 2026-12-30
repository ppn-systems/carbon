// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>
/// Bare rock in two calm tones. Marks lie only in groups of three to seven with three bare tiles and more between two
/// groups, and more of them along the walls than out in the middle.
/// </summary>
internal static class CaveFloorPainter
{
    private const int GroupCell = 6;
    private const int GroupSide = 3;
    private const float ToneStep = 16f;
    private const float ToneField = 112f;
    private const uint ToneSalt = 23u;
    private const uint GroupSalt = 29u;
    private const uint MarkSalt = 31u;

    /// <summary>Paints the floor tile of <paramref name="canvas"/>.</summary>
    public static void Paint(in TileCanvas canvas, in RockNeighbourhood around, in FloorStyle style)
    {
        Tones(in canvas, in style);
        Mark(in canvas, in around, in style);
    }

    // Broad patches of the two tones, their edges on the quarter of a tile.
    private static void Tones(in TileCanvas canvas, in FloorStyle style)
    {
        bool a = IsOther(canvas.Left + 8f, canvas.Top + 8f);
        bool b = IsOther(canvas.Left + 24f, canvas.Top + 8f);
        bool c = IsOther(canvas.Left + 8f, canvas.Top + 24f);
        bool d = IsOther(canvas.Left + 24f, canvas.Top + 24f);
        ColorRgba first = a ? style.ToneOther : style.Tone;
        canvas.Local(0f, 0f, TileCanvas.Side, TileCanvas.Side, first);
        if (b != a)
        {
            canvas.Local(ToneStep, 0f, ToneStep, ToneStep, b ? style.ToneOther : style.Tone);
        }

        if (c != a)
        {
            canvas.Local(0f, ToneStep, ToneStep, ToneStep, c ? style.ToneOther : style.Tone);
        }

        if (d != a)
        {
            canvas.Local(ToneStep, ToneStep, ToneStep, ToneStep, d ? style.ToneOther : style.Tone);
        }
    }

    private static bool IsOther(float x, float y)
    {
        float fx = x / ToneField;
        float fy = y / ToneField;
        int x0 = (int)MathF.Floor(fx);
        int y0 = (int)MathF.Floor(fy);
        float tx = fx - x0;
        float ty = fy - y0;
        float top = float.Lerp(CellHash.Unit(x0, y0, ToneSalt), CellHash.Unit(x0 + 1, y0, ToneSalt), tx);
        float bottom = float.Lerp(CellHash.Unit(x0, y0 + 1, ToneSalt), CellHash.Unit(x0 + 1, y0 + 1, ToneSalt), tx);
        return float.Lerp(top, bottom, ty) > 0.53f;
    }

    private static void Mark(in TileCanvas canvas, in RockNeighbourhood around, in FloorStyle style)
    {
        int row = (int)MathF.Floor(canvas.TileY / (float)GroupCell);
        int shifted = canvas.TileX + ((row & 1) * (GroupCell / 2));
        int column = (int)MathF.Floor(shifted / (float)GroupCell);
        int inX = shifted - (column * GroupCell);
        int inY = canvas.TileY - (row * GroupCell);
        if (inX >= GroupSide || inY >= GroupSide)
        {
            return;
        }

        uint group = CellHash.Of(column, row, GroupSalt);
        bool nearWall = around.Depth(0, 0) == 1 || NearRock(in around);
        if (!nearWall && group % 100u >= 35u)
        {
            return;
        }

        // Three to seven of the nine tiles, picked by walking them from a drawn start.
        int count = 3 + (int)((group >> 8) % 5u);
        int index = (inY * GroupSide) + inX;
        int order = (int)((((uint)index * 4u) + (group >> 16)) % 9u);
        if (order >= count)
        {
            return;
        }

        uint mark = CellHash.Of(canvas.TileX, canvas.TileY, MarkSalt);
        float x = 3f * (2 + ((mark >> 4) % 5u));
        float y = 3f * (2 + ((mark >> 8) % 5u));
        switch (mark % 3u)
        {
            case 0u:
                // Two pebbles and their shade.
                Pebble(in canvas, x, y, 6f, in style);
                Pebble(in canvas, x + 7.5f, y + 4.5f, 3f, in style);
                break;
            case 1u:
                // A crack that steps down to one side.
                canvas.Local(x - 3f, y, 7.5f, 1.5f, style.Joint);
                canvas.Local(x + 4.5f, y + 1.5f, 4.5f, 1.5f, style.Joint);
                canvas.Local(x + 9f, y + 3f, 3f, 1.5f, style.Joint);
                break;
            default:
                Pebble(in canvas, x, y, 4.5f, in style);
                canvas.Local(x - 4.5f, y + 4.5f, 3f, 1.5f, style.Dark);
                break;
        }
    }

    private static void Pebble(in TileCanvas canvas, float x, float y, float size, in FloorStyle style)
    {
        canvas.Local(x + 1.5f, y + 3f, size, 1.5f, style.Joint);
        canvas.Local(x, y, size, 3f, style.Dark);
        canvas.Local(x, y, size - 1.5f, 1.5f, style.Lit);
    }

    private static bool NearRock(in RockNeighbourhood around) =>
        around.Rock(0, -2) || around.Rock(0, 2) || around.Rock(-2, 0) || around.Rock(2, 0);
}
