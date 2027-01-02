// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Hud.Banners;

/// <summary>
/// The dark at the edge of the screen under the ground: columns of square cells that breathe very slowly, and with dread
/// broken fingers that reach about a fifth of the screen in. It is drawn under every plate, leaves out what stands on an
/// actor, and gives way to the low-health edge.
/// </summary>
internal static class DreadEdge
{
    /// <summary>The side of a cell, in canvas units.</summary>
    public const float Cell = 8f;

    /// <summary>The cells the dark reaches in at most: at full dread, in the deepest column, at the height of a breath.</summary>
    public const int MostCells = 13;

    /// <summary>The share of the screen the longest finger reaches in.</summary>
    public const float FingerShare = 0.2f;

    // The dread at which fingers begin, and the span over which they reach their full length.
    private const float FingersFrom = 0.35f;
    private const float FingersOver = 0.6f;

    private const float Column = 2f * Cell;

    // A finger: one in so many columns, so many cells thick at its root, and the width of the cold line on its flank.
    private const int FingerRun = 5;
    private const int RootCells = 5;
    private const float FlankWidth = 2f;

    private static readonly ColorRgba s_flank = new(58, 54, 92, 120);

    private static readonly ColorRgba s_dark = new(2, 2, 7, 255);

    // From the rim inward: each third of a column's depth is thinner than the one outside it.
    private static readonly byte[] s_tones = [240, 190, 115];

    // Past the last tone one cell of every column goes on, and the one beside it a step further: the ragged pixel fringe.
    private const byte NearFringe = 75;
    private const byte FarFringe = 40;

    /// <summary>Gets how many cells the dark reaches in at column <paramref name="column"/> of side <paramref name="side"/>.</summary>
    public static int Depth(in UnderworldMood mood, int side, int column)
    {
        // A ragged profile of its own for every side: two slow waves, never the same in neighbouring columns by much.
        float ragged = 0.5f + (0.3f * MathF.Sin((column * 0.55f) + (side * 2.1f))) + (0.2f * MathF.Sin((column * 1.7f) + (side * 4.4f)));
        float reach = 1f + (6f * mood.Dread) + (1.5f * ragged) + (mood.Breath * (0.5f + mood.Dread));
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
            int top = Depth(in mood, 0, i);
            int bottom = Depth(in mood, 1, i);
            Strip(batch, in mood, actors, top, x, 0f, width, 0f, 1f);
            Strip(batch, in mood, actors, bottom, x, viewportHeight, width, 0f, -1f);
            Finger(batch, in mood, actors, new Lane(0, i, top, FingerCells(viewportHeight)), x, 0f, 0f, 1f);
            Finger(batch, in mood, actors, new Lane(1, i, bottom, FingerCells(viewportHeight)), x, viewportHeight, 0f, -1f);
        }

        int down = (int)MathF.Ceiling(viewportHeight / Column);
        for (int i = 0; i < down; i++)
        {
            float y = i * Column;
            float height = MathF.Min(Column, viewportHeight - y);
            int left = Depth(in mood, 2, i);
            int right = Depth(in mood, 3, i);
            Strip(batch, in mood, actors, left, 0f, y, height, 1f, 0f);
            Strip(batch, in mood, actors, right, viewportWidth, y, height, -1f, 0f);
            Finger(batch, in mood, actors, new Lane(2, i, left, FingerCells(viewportWidth)), 0f, y, 1f, 0f);
            Finger(batch, in mood, actors, new Lane(3, i, right, FingerCells(viewportWidth)), viewportWidth, y, -1f, 0f);
        }
    }

    /// <summary>
    /// Gets how many cells past the body of the dark the finger of column <paramref name="column"/> of side
    /// <paramref name="side"/> reaches; 0 where none grows.
    /// </summary>
    /// <param name="mood">The mood.</param>
    /// <param name="side">Which side of the screen.</param>
    /// <param name="column">Which column of the side.</param>
    /// <param name="most">The cells the longest finger of this side reaches from the rim.</param>
    public static int Finger(in UnderworldMood mood, int side, int column, int most)
    {
        float grown = Math.Clamp((mood.Dread - FingersFrom) / FingersOver, 0f, 1f);
        uint hash = Hash(side, column);

        // Each grows to a length of its own and breathes in its own turn.
        if (grown <= 0f || !Grows(side, column))
        {
            return 0;
        }

        float own = 0.5f + (0.5f * (((hash >> 8) & 0xFF) / 255f));
        float stir = mood.StillMotion ? 0f : MathF.Sin((mood.Seconds * MathF.Tau / UnderworldMood.BreathSeconds) + ((hash >> 16) & 0xFF));
        int reach = (int)MathF.Round((most * own * grown) + stir);
        return Math.Max(0, reach - Depth(in mood, side, column));
    }

    private static int FingerCells(int extent) => (int)(extent * FingerShare / Cell);

    // One finger in each run of columns, at a place of its own in the run: never a comb.
    private static bool Grows(int side, int column)
    {
        int run = column / FingerRun;
        return column % FingerRun == (int)(Hash(side + 4, run) % FingerRun);
    }

    // A finger grows on from the body: thick at its root and thinner step by step, crooked, with gaps towards its tip and a
    // cold line down one flank, so that it is still a shape where the land behind it is as dark as it is.
    private static void Finger(
        GeometryBatch batch,
        in UnderworldMood mood,
        ReadOnlySpan<RectangleF> actors,
        Lane lane,
        float x,
        float y,
        float stepX,
        float stepY)
    {
        int length = Finger(in mood, lane.Side, lane.Column, lane.Most);
        uint hash = Hash(lane.Side, lane.Column);
        float wander = 0f;
        for (int i = 0; i < length; i++)
        {
            float along = i / (float)length;
            if ((i & 1) == 1)
            {
                uint turn = (hash >> (i % 27)) & 3u;
                wander += turn == 0u ? -Cell : turn == 1u ? Cell : 0f;
            }

            // The last third breaks up.
            if (along > 0.66f && ((hash >> (i % 23)) & 1u) != 0u)
            {
                continue;
            }

            int wide = Math.Max(1, (int)MathF.Ceiling((1f - along) * RootCells));
            float thick = wide * Cell;
            float offset = wander + ((RootCells - wide) / 2 * Cell);
            float near = (lane.Body + i) * Cell;
            RectangleF rect = stepY != 0f
                ? new RectangleF(x + offset, stepY > 0f ? y + near : y - near - Cell, thick, Cell)
                : new RectangleF(stepX > 0f ? x + near : x - near - Cell, y + offset, Cell, thick);
            if (Covers(actors, in rect))
            {
                continue;
            }

            byte alpha = along < 0.4f ? s_tones[0] : along < 0.75f ? s_tones[1] : s_tones[2];
            batch.FillRectangle(in rect, s_dark with { A = (byte)MathF.Round(alpha * mood.Depth) });
            RectangleF flank = stepY != 0f ? rect with { Width = FlankWidth } : rect with { Height = FlankWidth };
            batch.FillRectangle(in flank, s_flank with { A = (byte)MathF.Round(s_flank.A * mood.Depth * (1f - along)) });
        }
    }

    private static uint Hash(int side, int column)
    {
        uint hash = unchecked(((uint)column * 0x9E3779B1u) ^ ((uint)(side + 1) * 0x85EBCA77u));
        hash ^= hash >> 15;
        hash = unchecked(hash * 0x2C1B3C6Du);
        return hash ^ (hash >> 13);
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

    private readonly record struct Lane(int Side, int Column, int Body, int Most);
}
