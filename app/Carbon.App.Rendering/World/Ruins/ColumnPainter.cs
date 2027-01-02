// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Cells;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>
/// A root column: a thick shaft on a plinth that thins upward to a round-shouldered capital with the Root Flame. The
/// second look is its stump, snapped, with the crown lying beside it.
/// </summary>
internal static class ColumnPainter
{
    public const int Width = 50;
    public const int Height = 66;
    public const int AnchorX = 20;
    public const int Foot = 62;

    public static void Paint(CellSketch<RuinInk> s, int look)
    {
        ArgumentNullException.ThrowIfNull(s);

        // The plinth, two steps.
        RuinMasonry.Stone(s, new(9, 63), new(9, 58), new(11, 56), new(29, 56), new(31, 58), new(31, 63));
        s.Seal();

        if (look == 0)
        {
            RuinMasonry.Stone(s, new(12, 56), new(14, 18), new(26, 18), new(28, 56));
            RuinMasonry.Courses(s, 10, 30, 56, [41, 27], block: 22);
            RuinMasonry.Band(s, 10, 30, Foot);
            RuinMasonry.Growth(s, 13, 28, 5, 1);
            s.Seal();
            Capital(s, 20, 3);
        }
        else
        {
            // Snapped: a ragged top with the pale heart of the stone showing.
            RuinMasonry.Stone(s, new(12, 56), new(13, 34), new(16, 31), new(18, 36), new(22, 38), new(24, 32), new(27, 35), new(28, 56));
            RuinMasonry.Courses(s, 10, 30, 56, [45], block: 22);
            RuinMasonry.Band(s, 10, 30, Foot);
            s.Seal();
            s.Poly(RuinInk.StoneLit, new(13, 34), new(16, 31), new(18, 36), new(22, 38), new(24, 32), new(27, 35), new(24, 37), new(21, 41), new(17, 39));
            s.Seal(RuinInk.StoneShade);
            RuinMasonry.Fallen(s, 2, 64, 9, 6);

            // The crown on its side: the neck toward the stump, then the swelling block and the edge of its cap.
            RuinMasonry.Stone(s, new(26, 55), new(31, 54), new(31, 64), new(26, 63));
            s.Seal();
            RuinMasonry.Stone(s, new(31, 54), new(34, 52), new(42, 52), new(44, 54), new(44, 63), new(41, 65), new(33, 65), new(31, 64));
            RuinMasonry.RootFlame(s, 37, 53, ember: false);
            s.Seal();
            RuinMasonry.Stone(s, new(44, 53), new(46, 54), new(47, 57), new(47, 61), new(46, 64), new(44, 64));
            s.Seal();
        }
    }

    private static void Capital(CellSketch<RuinInk> s, int cx, int top)
    {
        // A neck ring, the swelling block with round shoulders, and a worn cap.
        RuinMasonry.Stone(s, new(cx - 8, top + 17), new(cx - 9, top + 14), new(cx + 9, top + 14), new(cx + 8, top + 17));
        s.Seal();
        RuinMasonry.Stone(s,
            new(cx - 9, top + 14), new(cx - 12, top + 9), new(cx - 12, top + 4), new(cx - 9, top + 1), new(cx - 4, top),
            new(cx + 5, top), new(cx + 10, top + 1), new(cx + 13, top + 4), new(cx + 13, top + 9), new(cx + 10, top + 14));
        RuinMasonry.RootFlame(s, cx, top + 2, ember: false);
        RuinMasonry.Growth(s, cx - 10, top + 2, 5, 3);
        s.Seal();
    }
}
