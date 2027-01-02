// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Rendering.World.Underground;

/// <summary>
/// The climb between the mine and the land under it: the walls of the shaft going by the hero on the rope, then the view
/// opening on where they come to stand. Down, a cold glow rises from below; up, a pale light grows from above. Reduce Motion
/// keeps only a short fade. Allocation-free.
/// </summary>
internal static class DeepClimbFilm
{
    /// <summary>The seconds the film runs.</summary>
    public const float Duration = 1.6f;

    /// <summary>The seconds it runs under Reduce Motion.</summary>
    public const float StillDuration = 0.5f;

    /// <summary>The second at which the view begins to open on the world.</summary>
    public const float OpenStart = 0.95f;

    private const int Course = 14;
    private const int SmallestOpening = 8;
    private const int BeamGap = 92;
    private const float Travel = 260f;

    private static readonly ColorRgba s_void = new(8, 9, 14, 255);
    private static readonly ColorRgba s_stone = new(54, 52, 62, 255);
    private static readonly ColorRgba s_stoneLit = new(82, 80, 94, 255);
    private static readonly ColorRgba s_stoneMid = new(45, 43, 54, 255);
    private static readonly ColorRgba s_glint = new(226, 252, 250, 255);
    private static readonly ColorRgba s_stoneDark = new(36, 35, 44, 255);
    private static readonly ColorRgba s_rope = new(166, 130, 84, 255);
    private static readonly ColorRgba s_ropeDark = new(104, 78, 52, 255);
    private static readonly ColorRgba s_cloak = new(132, 58, 50, 255);
    private static readonly ColorRgba s_cloakDark = new(94, 40, 38, 255);
    private static readonly ColorRgba s_skin = new(222, 176, 136, 255);
    private static readonly ColorRgba s_hair = new(70, 46, 34, 255);
    private static readonly ColorRgba s_boot = new(48, 34, 28, 255);
    private static readonly ColorRgba s_below = new(110, 210, 220, 255);
    private static readonly ColorRgba s_above = new(255, 214, 150, 255);

    /// <summary>
    /// Paints the frame <paramref name="elapsed"/> seconds into the film on a screen of <paramref name="grid"/> cells.
    /// </summary>
    public static void Paint(ICellCanvas canvas, in CellGrid grid, float elapsed, bool down, bool reduceMotion)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (reduceMotion)
        {
            float left = 1f - Math.Clamp(elapsed / StillDuration, 0f, 1f);
            canvas.Fill(0, 0, grid.Columns, grid.Rows, s_void with { A = (byte)(left * 255f) });
            return;
        }

        int cx = grid.Columns / 2;
        int cy = grid.Rows / 2;
        if (elapsed < OpenStart)
        {
            Shaft(canvas, in grid, elapsed, down, new Opening(cx, cy, 0, 0));
            return;
        }

        float open = Math.Clamp((elapsed - OpenStart) / (Duration - OpenStart), 0f, 1f);
        int radius = (int)(open * open * MathF.Sqrt((cx * cx) + (cy * cy)) * 1.15f) + (int)(open * 14f);
        Opening hole = radius < SmallestOpening ? new Opening(cx, cy, 0, 0) : new Opening(cx, cy, radius, radius * 4 / 5);
        Shaft(canvas, in grid, elapsed, down, in hole);
        if (hole.Width > 0)
        {
            Rim(canvas, in grid, in hole, down);
        }
    }

    // The distance the walls have gone by: slow off the top, fast in the middle, slowing to the landing.
    private static int Gone(float elapsed)
    {
        float share = Math.Clamp(elapsed / (OpenStart + 0.25f), 0f, 1f);
        return (int)(Travel * share * share * (3f - (2f * share)));
    }

    private static void Shaft(ICellCanvas canvas, in CellGrid grid, float elapsed, bool down, in Opening hole)
    {
        int scroll = down ? Gone(elapsed) : -Gone(elapsed);
        int half = Math.Max(24, grid.Columns / 7);
        Rect(canvas, in grid, 0, grid.Columns, 0, grid.Rows, s_void, in hole);
        Wall(canvas, in grid, 0, hole.X - half, scroll, -1, down, in hole);
        Wall(canvas, in grid, hole.X + half, grid.Columns, scroll, 1, down, in hole);
        Glow(canvas, in grid, elapsed, down, half, in hole);
        if (!down)
        {
            Timbers(canvas, in grid, scroll, half, in hole);
        }
        if (hole.Width == 0 && elapsed < OpenStart + 0.08f)
        {
            Grit(canvas, in grid, elapsed, scroll, hole.X, half);
            Climber(canvas, hole.X, hole.Y, elapsed, down);
        }
    }

    // One side of the shaft: rough courses of uneven height, each stone its own size and tone with its corners knocked off.
    private static void Wall(
        ICellCanvas canvas, in CellGrid grid, int left, int right, int scroll, int side, bool down, in Opening hole)
    {
        int first = FloorDivide(scroll, Course) - 1;
        for (int course = first; (course * Course) - scroll < grid.Rows; course++)
        {
            int top = (course * Course) - scroll + CellHash.Range(course, side + 13, -3, 3);
            int bottom = ((course + 1) * Course) - scroll + CellHash.Range(course + 1, side + 13, -3, 3);
            int jag = CellHash.Range(course, side, -6, 6);
            int edge = side < 0 ? right + jag : left + jag;
            int from = side < 0 ? left : edge;
            int to = side < 0 ? edge : right;
            int x = from - CellHash.Range(course, side + 7, 0, 10);
            for (int block = 0; x < to; block++)
            {
                int width = CellHash.Range((course * 31) + block, side, 9, 30);
                int start = Math.Max(x, from);
                int end = Math.Min(x + width, to);
                float tone = CellHash.Value(course * 17, (block * 5) + side);
                ColorRgba face = tone > 0.66f ? s_stone : tone > 0.33f ? s_stoneMid : s_stoneDark;
                Rect(canvas, in grid, start + 2, end - 1, top + 1, top + 2, s_stoneLit, in hole);
                Rect(canvas, in grid, start + 1, end, top + 2, bottom - 1, face, in hole);
                Rect(canvas, in grid, start + 2, end - 1, bottom - 1, bottom, s_stoneDark, in hole);
                if (CellHash.Value(course * 53, (block * 11) + side) > 0.85f)
                {
                    int crack = start + CellHash.Range(course, block + 3, 2, Math.Max(3, end - start - 3));
                    Rect(canvas, in grid, crack, crack + 1, top + 3, top + 6, s_void, in hole);
                    Rect(canvas, in grid, crack + 1, crack + 2, top + 5, bottom - 2, s_void, in hole);
                }

                x += width;
            }

            int lip = side < 0 ? edge - 2 : edge;
            Rect(canvas, in grid, lip, lip + 2, top + 2, bottom - 1, s_stoneLit, in hole);

            // Going down, crystals shine out of the deeper rock; going up, the miners' timbers come back.
            int deep = down ? course : -course;
            if (down && deep > 5 && CellHash.Value(course, side + 21) > 0.72f)
            {
                Crystal(canvas, in grid, side < 0 ? edge - 2 : edge + 1, top + 4, side, in hole);
            }
        }

        // The rock fades into the dark away from the rope.
        for (int band = 0; band < 5; band++)
        {
            int span = (right - left) * (5 - band) / 7;
            int from = side < 0 ? left : right - span;
            Rect(canvas, in grid, from, from + span, 0, grid.Rows, s_void with { A = 45 }, in hole);
        }
    }

    private static void Crystal(ICellCanvas canvas, in CellGrid grid, int x, int y, int side, in Opening hole)
    {
        int inward = -side;
        Rect(canvas, in grid, x - 5, x + 7, y - 6, y + 8, s_below with { A = 22 }, in hole);
        Rect(canvas, in grid, x - 3, x + 5, y - 4, y + 6, s_below with { A = 34 }, in hole);
        Rect(canvas, in grid, x, x + 3, y - 3, y + 5, s_below, in hole);
        Rect(canvas, in grid, x + (inward * 3), x + (inward * 3) + 2, y - 1, y + 5, s_below with { A = 210 }, in hole);
        Rect(canvas, in grid, x - (inward * 2), x - (inward * 2) + 2, y + 1, y + 5, s_below with { A = 150 }, in hole);
        Rect(canvas, in grid, x, x + 1, y - 3, y + 1, s_glint, in hole);
    }

    // The miners' beams across the shaft, coming back as the mine nears.
    private static void Timbers(ICellCanvas canvas, in CellGrid grid, int scroll, int half, in Opening hole)
    {
        int first = FloorDivide(scroll, BeamGap);
        for (int beam = first; (beam * BeamGap) - scroll < grid.Rows; beam++)
        {
            int y = (beam * BeamGap) - scroll;
            int left = hole.X - half - 10;
            int right = hole.X + half + 10;
            Rect(canvas, in grid, left, right, y, y + 7, s_ropeDark, in hole);
            Rect(canvas, in grid, left, right, y, y + 2, s_rope, in hole);
            Rect(canvas, in grid, left, right, y + 7, y + 9, s_void with { A = 150 }, in hole);
            Rect(canvas, in grid, left + 4, left + 7, y + 3, y + 6, s_boot, in hole);
            Rect(canvas, in grid, right - 7, right - 4, y + 3, y + 6, s_boot, in hole);
        }
    }

    // A cone of light from the end the hero is making for, brighter the nearer it is.
    private static void Glow(ICellCanvas canvas, in CellGrid grid, float elapsed, bool down, int half, in Opening hole)
    {
        float near = Math.Clamp(elapsed / OpenStart, 0f, 1f);
        ColorRgba color = down ? s_below : s_above;
        int reach = (int)(grid.Rows * (0.3f + (0.5f * near)));
        const int Bands = 12;
        for (int band = 0; band < Bands; band++)
        {
            int height = reach * (Bands - band) / Bands;
            int spread = half + 14 - (band * 2);
            int top = down ? grid.Rows - height : 0;
            ColorRgba light = color with { A = (byte)(5f + (8f * near)) };
            Rect(canvas, in grid, hole.X - spread, hole.X + spread, top, top + height, light, in hole);
        }
    }

    // Small stones knocked loose, which fall faster than the walls go by.
    private static void Grit(ICellCanvas canvas, in CellGrid grid, float elapsed, int scroll, int cx, int half)
    {
        int span = grid.Rows + 20;
        for (int i = 0; i < 40; i++)
        {
            int x = cx - half + 4 + CellHash.Range(i, 3, 0, (half * 2) - 9);
            int y = CellHash.Range(i, 5, 0, span - 1) - scroll + (int)(elapsed * (60 + CellHash.Range(i, 9, 0, 90)));
            y = ((y % span) + span) % span;
            int length = 1 + CellHash.Range(i, 11, 0, 3);
            canvas.Fill(x, y - 10, 1, length, s_stoneLit with { A = 150 });
        }
    }

    // The hero on the rope, seen from behind, hand over hand; the rope runs the whole height of the shaft.
    private static void Climber(ICellCanvas canvas, int cx, int cy, float elapsed, bool down)
    {
        int pull = ((int)(elapsed * 7f) & 1) * 3;
        int x = cx + (int)MathF.Round(MathF.Sin(elapsed * 5f) * 1.4f);
        int y = cy - 20;
        for (int row = 0; row < cy * 2; row += 4)
        {
            int lean = row >= y && row < y + 44 ? x - cx : (x - cx) / 2;
            canvas.Fill(cx + lean - 1, row, 3, 3, s_rope);
            canvas.Fill(cx + lean - 1, row + 3, 3, 1, s_ropeDark);
        }

        // Both arms up to the rope, one fist above the other.
        Arm(canvas, x - 2, y - 2 + pull, y + 17, -1);
        Arm(canvas, x + 2, y + 1 - pull, y + 17, 1);

        // Head, shoulders, the cloak hanging loose and the pack on it.
        canvas.Fill(x - 5, y + 7, 11, 10, s_hair);
        canvas.Fill(x - 4, y + 6, 9, 1, s_hair);
        canvas.Fill(x - 8, y + 16, 17, 6, s_cloak);
        canvas.Fill(x - 7, y + 22, 15, 6, s_cloak);
        canvas.Fill(x - 8, y + 28, 17, 4, s_cloakDark);
        canvas.Fill(x - 5, y + 18, 11, 10, s_ropeDark);
        canvas.Fill(x - 5, y + 18, 11, 3, s_rope);
        canvas.Fill(x - 1, y + 20, 3, 3, s_boot);

        // One knee drawn up, the other leg reaching, the boots closed on the rope.
        canvas.Fill(x - 6, y + 32, 5, 7 - pull, s_hair);
        canvas.Fill(x + 2, y + 32, 5, 4 + pull, s_hair);
        canvas.Fill(x - 5, y + 39 - pull, 5, 3, s_boot);
        canvas.Fill(x + 1, y + 36 + pull, 5, 3, s_boot);

        // The light of the far end catches the side of the hero that faces it.
        ColorRgba rim = (down ? s_below : s_above) with { A = 190 };
        if (down)
        {
            canvas.Fill(x - 8, y + 31, 17, 1, rim);
            canvas.Fill(x - 5, y + 38 - pull + 3, 5, 1, rim);
        }
        else
        {
            canvas.Fill(x - 4, y + 6, 9, 1, rim);
            canvas.Fill(x - 8, y + 16, 3, 1, rim);
            canvas.Fill(x + 6, y + 16, 3, 1, rim);
        }
    }

    // Upper arm out from the shoulder to the elbow, forearm back in to the fist on the rope.
    private static void Arm(ICellCanvas canvas, int x, int hand, int shoulder, int side)
    {
        int elbow = hand + 11;
        canvas.Fill(x + (side * 8) - 1, elbow, 4, shoulder - elbow + 2, s_cloak);
        canvas.Fill(x + (side * 6) - 1, elbow - 3, 3, 5, s_cloakDark);
        canvas.Fill(x + (side * 4) - 1, elbow - 6, 3, 5, s_cloakDark);
        canvas.Fill(x + (side * 2) - 1, hand + 3, 3, 3, s_cloakDark);
        canvas.Fill(x - 2, hand, 5, 4, s_skin);
    }

    // A thin lit ring where the dark is opening.
    private static void Rim(ICellCanvas canvas, in CellGrid grid, in Opening hole, bool down)
    {
        ColorRgba color = (down ? s_below : s_above) with { A = 110 };
        int rx = hole.Width;
        int ry = hole.Height;
        for (int dy = -ry - 2; dy <= ry + 2; dy++)
        {
            int y = hole.Y + dy;
            if (y < 0 || y >= grid.Rows)
            {
                continue;
            }

            int outer = CellCanvasShapes.HalfWidth(dy, rx + 3, ry + 2);
            int inner = Math.Abs(dy) > ry ? 0 : CellCanvasShapes.HalfWidth(dy, rx, ry);
            canvas.Fill(hole.X - outer, y, outer - inner, 1, color);
            canvas.Fill(hole.X + inner + 1, y, outer - inner, 1, color);
        }
    }

    // A rectangle of the shaft with the opening ellipse cut out of it, one row at a time where they meet.
    private static void Rect(
        ICellCanvas canvas, in CellGrid grid, int left, int right, int top, int bottom, ColorRgba color, in Opening hole)
    {
        left = Math.Max(0, left);
        right = Math.Min(grid.Columns, right);
        top = Math.Max(0, top);
        bottom = Math.Min(grid.Rows, bottom);
        if (right <= left || bottom <= top)
        {
            return;
        }

        if (hole.Width <= 0 || bottom <= hole.Y - hole.Height || top > hole.Y + hole.Height)
        {
            canvas.Fill(left, top, right - left, bottom - top, color);
            return;
        }

        for (int y = top; y < bottom; y++)
        {
            if (Math.Abs(y - hole.Y) > hole.Height)
            {
                canvas.Fill(left, y, right - left, 1, color);
                continue;
            }

            int half = CellCanvasShapes.HalfWidth(y - hole.Y, hole.Width, hole.Height);
            canvas.Fill(left, y, Math.Min(right, hole.X - half) - left, 1, color);
            int from = Math.Max(left, hole.X + half + 1);
            canvas.Fill(from, y, right - from, 1, color);
        }
    }

    private static int FloorDivide(int value, int by) => (value / by) - (value % by < 0 ? 1 : 0);

    // The part of the screen already opened on the world: an ellipse round (X, Y), nothing while its width is 0.
    private readonly record struct Opening(int X, int Y, int Width, int Height);
}
