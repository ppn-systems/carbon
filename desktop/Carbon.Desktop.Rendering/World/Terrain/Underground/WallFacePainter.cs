// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>
/// The face of a wall in its three bands: the dark foot, the large blocks and the lit crest. It is laid over the whole
/// wall from its foot up, and each tile keeps its own part of it.
/// </summary>
internal static class WallFacePainter
{
    private const float RoughCourse = 11f;
    private const float CutCourse = 8f;
    private const float RoughBlock = 20f;
    private const float CutBlock = 24f;
    private const float Cell = 1.5f;
    private const uint BlockSalt = 17u;
    private const uint CrestSalt = 19u;

    private static readonly ColorRgba s_footShade = new(0x14, 0x12, 0x2A, 0x80);
    private static readonly ColorRgba s_sideShade = new(0x10, 0x10, 0x20, 0x90);
    private static readonly ColorRgba s_sideLit = new(0x9A, 0xA4, 0xC8, 0x50);

    /// <summary>Paints what of the wall with its foot at <paramref name="foot"/> lies on the canvas.</summary>
    /// <param name="canvas">The tile.</param>
    /// <param name="column">The rock tile whose face this is, which the floor lies south of.</param>
    /// <param name="foot">The lower edge of the wall in picture units.</param>
    /// <param name="height">How high it stands.</param>
    /// <param name="style">What it is built of.</param>
    /// <param name="footHeight">The dark foot.</param>
    /// <param name="crestHeight">The lit crest.</param>
    public static void Paint(
        in TileCanvas canvas, in RockNeighbourhood column, float foot, float height, in WallStyle style, float footHeight,
        float crestHeight)
    {
        float left = canvas.Left;
        float right = left + TileCanvas.Side;
        float top = foot - height;
        canvas.Fill(left, top, right, foot, style.Seam);

        int row = (int)MathF.Round(foot / TileCanvas.Side);
        float course = style.Cut ? CutCourse : RoughCourse;
        float width = style.Cut ? CutBlock : RoughBlock;
        int courses = (int)MathF.Ceiling((height - footHeight - crestHeight) / course);
        for (int k = 0; k < courses; k++)
        {
            float lower = foot - footHeight - (k * course);
            float upper = MathF.Max(lower - course, top + crestHeight);
            float offset = (k & 1) == 0 ? 0f : width * 0.5f;
            int first = (int)MathF.Floor((left - offset) / width) - 1;
            int last = (int)MathF.Floor((right - offset) / width) + 1;
            for (int i = first; i <= last; i++)
            {
                float from = (i * width) + offset + Jitter(i, row, k, style.Cut);
                float to = ((i + 1) * width) + offset + Jitter(i + 1, row, k, style.Cut);
                Stone(in canvas, from, upper, to, lower, CellHash.Of(i, (row * 7) + k, BlockSalt), in style);
            }
        }

        canvas.Fill(left, foot - footHeight, right, foot, style.Foot);
        canvas.Fill(left, foot - footHeight - 3f, right, foot - footHeight, s_footShade);
        Crest(in canvas, top, crestHeight, in style);

        if (!column.Rock(-1, 0))
        {
            canvas.Fill(left, top, left + 3f, foot, s_sideLit);
        }

        if (!column.Rock(1, 0))
        {
            canvas.Fill(right - 3f, top, right, foot, s_sideShade);
        }
    }

    private static float Jitter(int block, int row, int course, bool cut) =>
        cut ? 0f : ((CellHash.Of(block, (row * 7) + course, CrestSalt) % 7u) - 3f) * Cell;

    private static void Stone(in TileCanvas canvas, float from, float upper, float to, float lower, uint draw, in WallStyle style)
    {
        ColorRgba body = (draw & 1u) == 0u ? style.Block : style.BlockDeep;
        canvas.Fill(from + Cell, upper + Cell, to, lower - Cell, body);
        canvas.Fill(from + Cell, upper + Cell, to - Cell, upper + (Cell * 2f), style.BlockLit);
        if (style.Cut)
        {
            return;
        }

        // A broken stone: a corner is gone, and now and then a split runs down from it.
        float notch = Cell * (1 + ((draw >> 3) % 2));
        canvas.Fill(to - notch, upper + Cell, to, upper + Cell + notch, style.Seam);
        canvas.Fill(from + Cell, lower - Cell - notch, from + Cell + notch, lower - Cell, style.Seam);
        if ((draw >> 8) % 3u == 0u)
        {
            float x = from + 6f + ((draw >> 12) % 5u * Cell);
            canvas.Fill(x, upper + (Cell * 2f), x + Cell, upper + 6f, style.Seam);
            canvas.Fill(x + Cell, upper + 6f, x + (Cell * 2f), upper + 9f, style.Seam);
        }
    }

    // Two lit cells along the top, the edge of a rough wall broken by a cell here and there.
    private static void Crest(in TileCanvas canvas, float top, float height, in WallStyle style)
    {
        const float Segment = 8f;
        for (int i = 0; i < 4; i++)
        {
            float x = canvas.Left + (i * Segment);
            uint draw = CellHash.Of((int)(x / Segment), (int)top, CrestSalt);
            float sink = style.Cut ? 0f : (draw % 3u == 0u ? Cell : 0f);
            canvas.Fill(x, top + sink, x + Segment, top + sink + height, style.Crest);
            canvas.Fill(x, top + sink + height, x + Segment, top + sink + height + Cell, style.CrestShade);
            if (style.Cut)
            {
                canvas.Fill(x, top, x + Cell, top + height, style.CrestShade);
            }
        }
    }
}
