// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Hud.Banners;

/// <summary>
/// The dark at the edge of the screen under the ground: columns of square cells that breathe very slowly and reach further
/// in with dread. It is drawn under every plate, leaves out what stands on an actor, and gives way to the low-health edge.
/// </summary>
internal static class DreadEdge
{
    /// <summary>The side of a cell, in canvas units.</summary>
    public const float Cell = 8f;

    /// <summary>The cells the dark reaches in at most: at full dread, in the deepest column, at the height of a breath.</summary>
    public const int MostCells = 13;

    private const float Column = 2f * Cell;

    private static readonly ColorRgba s_dark = new(7, 8, 22, 255);

    // From the rim inward: each third of a column's depth is thinner than the one outside it.
    private static readonly byte[] s_tones = [215, 160, 100];

    // Past the last tone one cell of every column goes on, and the one beside it a step further: the ragged pixel fringe.
    private const byte NearFringe = 75;
    private const byte FarFringe = 40;

    /// <summary>Gets how many cells the dark reaches in at column <paramref name="column"/> of side <paramref name="side"/>.</summary>
    public static int Depth(in UnderworldMood mood, int side, int column)
    {
        // A ragged profile of its own for every side: two slow waves, never the same in neighbouring columns by much.
        float ragged = 0.5f + (0.3f * MathF.Sin((column * 0.55f) + (side * 2.1f))) + (0.2f * MathF.Sin((column * 1.7f) + (side * 4.4f)));
        float reach = 1f + (7f * mood.Dread) + (1.5f * ragged) + (mood.Breath * (0.5f + mood.Dread));
        return Math.Clamp((int)MathF.Round(reach), 0, MostCells);
    }

    /// <summary>Draws the edge.</summary>
    /// <param name="batch">The begun geometry batch.</param>
    /// <param name="mood">The mood; above ground nothing is drawn.</param>
    /// <param name="viewportWidth">Canvas width.</param>
    /// <param name="viewportHeight">Canvas height.</param>
    /// <param name="actors">Where actors stand on the canvas; no cell is laid over one.</param>
    /// <param name="lowHealth">The alpha of the low-health warning; above 0 the dark is gone.</param>
    public static void Draw(
        GeometryBatch batch,
        in UnderworldMood mood,
        int viewportWidth,
        int viewportHeight,
        ReadOnlySpan<RectangleF> actors,
        float lowHealth)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (mood.IsNeutral || lowHealth > 0f)
        {
            return;
        }

        int across = (int)MathF.Ceiling(viewportWidth / Column);
        for (int i = 0; i < across; i++)
        {
            float x = i * Column;
            float width = MathF.Min(Column, viewportWidth - x);
            Strip(batch, in mood, actors, Depth(in mood, 0, i), x, 0f, width, 0f, 1f);
            Strip(batch, in mood, actors, Depth(in mood, 1, i), x, viewportHeight, width, 0f, -1f);
        }

        int down = (int)MathF.Ceiling(viewportHeight / Column);
        for (int i = 0; i < down; i++)
        {
            float y = i * Column;
            float height = MathF.Min(Column, viewportHeight - y);
            Strip(batch, in mood, actors, Depth(in mood, 2, i), 0f, y, height, 1f, 0f);
            Strip(batch, in mood, actors, Depth(in mood, 3, i), viewportWidth, y, height, -1f, 0f);
        }
    }

    // One column of the dark, from its place on the rim inward by (stepX, stepY), in three tones.
    private static void Strip(
        GeometryBatch batch,
        in UnderworldMood mood,
        ReadOnlySpan<RectangleF> actors,
        int cells,
        float x,
        float y,
        float width,
        float stepX,
        float stepY)
    {
        int done = 0;
        for (int tone = 0; tone < s_tones.Length; tone++)
        {
            // The rim tone takes what does not divide, so a shallow column is still dark at the rim.
            int count = (cells - done + (s_tones.Length - tone - 1)) / (s_tones.Length - tone);
            if (count <= 0)
            {
                continue;
            }

            float near = done * Cell;
            float far = (done + count) * Cell;
            done += count;
            RectangleF rect = stepY != 0f
                ? new RectangleF(x, stepY > 0f ? y + near : y - far, width, far - near)
                : new RectangleF(stepX > 0f ? x + near : x - far, y, far - near, width);
            if (!Covers(actors, in rect))
            {
                batch.FillRectangle(in rect, s_dark with { A = (byte)MathF.Round(s_tones[tone] * mood.Depth) });
            }
        }

        if (cells > 0)
        {
            Fringe(batch, in mood, actors, done, x, y, stepX, stepY, NearFringe);
            Fringe(batch, in mood, actors, done + 1, x + (stepY != 0f ? Cell : 0f), y + (stepX != 0f ? Cell : 0f), stepX, stepY, FarFringe);
        }
    }

    // One cell of a column, "depth" cells in from the rim.
    private static void Fringe(
        GeometryBatch batch,
        in UnderworldMood mood,
        ReadOnlySpan<RectangleF> actors,
        int depth,
        float x,
        float y,
        float stepX,
        float stepY,
        byte alpha)
    {
        float near = depth * Cell;
        RectangleF rect = stepY != 0f
            ? new RectangleF(x, stepY > 0f ? y + near : y - near - Cell, Cell, Cell)
            : new RectangleF(stepX > 0f ? x + near : x - near - Cell, y, Cell, Cell);
        if (!Covers(actors, in rect))
        {
            batch.FillRectangle(in rect, s_dark with { A = (byte)MathF.Round(alpha * mood.Depth) });
        }
    }

    private static bool Covers(ReadOnlySpan<RectangleF> actors, in RectangleF rect)
    {
        for (int i = 0; i < actors.Length; i++)
        {
            RectangleF actor = actors[i];
            if (rect.X < actor.Right && actor.X < rect.Right && rect.Y < actor.Bottom && actor.Y < rect.Bottom)
            {
                return true;
            }
        }

        return false;
    }
}
