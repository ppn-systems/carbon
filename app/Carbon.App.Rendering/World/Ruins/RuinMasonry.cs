// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Cells;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>
/// What the pieces are built of, the same as the walls of the ruins: large blocks in uneven courses, one dark band, the
/// one ornament of the Root Flame, and fallen blocks. Lit from the upper left.
/// </summary>
internal static class RuinMasonry
{
    /// <summary>How many rows over its foot the one dark band runs through every piece that is as high.</summary>
    public const int BandOver = 14;

    private static readonly string[] s_flame =
    [
        "....#....",
        "....#....",
        "...###...",
        "..#####..",
        "..##.##..",
        "...###...",
        ".........",
        "##..#..##",
        "..#.#.#..",
        "...###...",
        ".##.#.##.",
    ];

    // Where there is less room, the drop and its roots stand closer.
    private static readonly string[] s_lowFlame =
        ["....#....", "...###...", "..##.##..", "...###...", "##..#..##", "..#.#.#..", "...###...", ".##.#.##."];

    /// <summary>A shaped stone as one part: its silhouette, then its light from the upper left.</summary>
    public static void Stone(CellSketch<RuinInk> s, params ReadOnlySpan<Vector2> points)
    {
        s.Poly(RuinInk.Stone, points);
        s.Bevel(RuinInk.Stone, RuinInk.StoneLit, RuinInk.StoneShade);
    }

    /// <summary>
    /// Cuts the part in hand into courses: a joint at each of <paramref name="joints"/>, with upright joints that never
    /// line up from one course to the next.
    /// </summary>
    public static void Courses(CellSketch<RuinInk> s, int left, int right, int bottom, ReadOnlySpan<int> joints, int block = 15)
    {
        int low = bottom;
        for (int course = 0; course < joints.Length; course++)
        {
            int joint = joints[course];
            for (int x = left; x <= right; x++)
            {
                s.Mark(x, joint, RuinInk.StoneShade);
                s.Mark(x, joint + 1, RuinInk.StoneLit);
            }

            for (int x = left + 5 + (course * 7 % block); x < right; x += block + (((x * 3) + course) % 4))
            {
                for (int y = joint + 1; y < low; y++)
                {
                    s.Mark(x, y, RuinInk.StoneShade);
                    s.Mark(x + 1, y, RuinInk.StoneLit);
                }
            }

            low = joint;
        }
    }

    /// <summary>Draws the dark band over the part in hand.</summary>
    public static void Band(CellSketch<RuinInk> s, int left, int right, int foot)
    {
        for (int x = left; x <= right; x++)
        {
            int y = foot - BandOver;
            s.Mark(x, y - 1, RuinInk.StoneShade);
            s.Mark(x, y, RuinInk.Band);
            s.Mark(x, y + 1, RuinInk.Band);
            s.Mark(x, y + 2, RuinInk.Band);
            s.Mark(x, y + 3, RuinInk.StoneLit);
        }
    }

    /// <summary>
    /// The Root Flame, cut as a dark groove: a drop-shaped flame over three crossing roots, about nine cells wide and
    /// eleven high. A dull ember sits in it where <paramref name="ember"/>.
    /// </summary>
    public static void RootFlame(CellSketch<RuinInk> s, int cx, int top, bool ember, bool low = false)
    {
        string[] rows = low ? s_lowFlame : s_flame;
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                if (rows[y][x] == '#')
                {
                    s.Mark(cx - 4 + x, top + y, RuinInk.Band);
                }
            }
        }

        if (ember)
        {
            int heart = low ? top + 2 : top + 4;
            s.Mark(cx, heart, RuinInk.Ember);
            s.Mark(cx, heart - 1, RuinInk.EmberDeep);
        }
    }

    /// <summary>A fallen block lying on the ground, its foot at <paramref name="y"/>.</summary>
    public static void Fallen(CellSketch<RuinInk> s, int x, int y, int width, int height, int tip = 0)
    {
        Stone(s, new(x, y), new(x + 1, y - height + tip), new(x + width - 1, y - height - tip), new(x + width, y - 1), new(x + width - 2, y));
        s.Seal();
    }

    /// <summary>The one growth of the region in a small cluster, on whatever the part in hand covers.</summary>
    public static void Growth(CellSketch<RuinInk> s, int x, int y, int wide, int salt)
    {
        for (int i = 0; i < wide; i++)
        {
            int down = (int)(CellHash.Value(x + i, y + salt) * 3f);
            s.Mark(x + i, y, RuinInk.GrowthLit);
            if (CellHash.Value(x + i, y + salt + 5) < 0.4f)
            {
                s.Mark(x + i, y - 1, RuinInk.GrowthLit);
            }

            for (int d = 1; d <= down; d++)
            {
                s.Mark(x + i, y + d, RuinInk.Growth);
            }
        }
    }
}
