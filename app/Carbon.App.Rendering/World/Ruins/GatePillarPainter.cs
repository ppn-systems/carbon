// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Cells;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>
/// A pillar of a great temple's gate: square and tapering, with the spring of the fallen arch leaning into the gate and a
/// slit of ember. The first look stands west of its gate, the second east of it; neither is the other turned over, for both
/// are lit from the upper left.
/// </summary>
internal static class GatePillarPainter
{
    public const int Width = 54;
    public const int Height = 68;
    public const int AnchorX = 27;
    public const int Foot = 64;

    public static void Paint(CellSketch<RuinInk> s, int look)
    {
        ArgumentNullException.ThrowIfNull(s);
        s.Across = 1;

        RuinMasonry.Stone(s, new(15, 65), new(15, 59), new(17, 57), new(35, 57), new(37, 59), new(37, 65));
        s.Seal();

        // The spring: what is left of the arch curves up out of the pillar over the way, and ends where it broke.
        int side = look == 0 ? 1 : -1;
        Vector2 At(int east, int y) => new(26 + (side * east), y);
        RuinMasonry.Stone(s,
            At(5, 32), At(5, 19), At(8, 12), At(13, 7), At(19, 4), At(25, 4), At(23, 7), At(25, 8), At(22, 11), At(24, 13),
            At(19, 13), At(14, 16), At(11, 21), At(10, 28));
        foreach ((Vector2 inner, Vector2 outer) in (ReadOnlySpan<(Vector2, Vector2)>)
            [(At(10, 23), At(5, 20)), (At(13, 17), At(9, 11)), (At(19, 13), At(17, 5))])
        {
            s.Line(RuinInk.StoneShade, inner, outer);
        }

        s.Seal();

        // The shaft, its front face and the narrower flank turned from the light.
        RuinMasonry.Stone(s, new(17, 57), new(19, 14), new(33, 14), new(35, 57));
        RuinMasonry.Courses(s, 14, 38, 57, [44, 30, 22], block: 20);
        for (int y = 15; y < 57; y++)
        {
            for (int x = 30 + ((y - 14) / 22); x < 36; x++)
            {
                s.Mark(x, y, RuinInk.StoneShade);
            }
        }

        RuinMasonry.Band(s, 14, 38, Foot);
        s.Seal();

        // The slit, cut deep, the ember far inside it.
        s.Poly(RuinInk.Band, new(22, 32), new(24, 29), new(27, 29), new(29, 32), new(29, 46), new(22, 46));
        s.Rect(24, 32, 3, 13, RuinInk.EmberDeep);
        s.Rect(25, 35, 1, 9, RuinInk.Ember);
        s.Rect(25, 39, 1, 3, RuinInk.EmberHot);
        s.Seal(RuinInk.StoneLit);

        // The cap, round in the shoulder, with the flame on a block below it.
        RuinMasonry.Stone(s, new(15, 16), new(15, 11), new(17, 7), new(21, 5), new(31, 5), new(35, 7), new(37, 11), new(37, 16));
        RuinMasonry.Growth(s, 18, 6, 6, 5);
        s.Seal();
        RuinMasonry.Stone(s, new(20, 16), new(32, 16), new(32, 28), new(20, 28));
        RuinMasonry.RootFlame(s, 26, 17, ember: true);
        s.Seal();

        RuinMasonry.Fallen(s, look == 0 ? 39 : 3, 66, 10, 7, look == 0 ? -1 : 1);
    }
}
