// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Cells;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>
/// The ember bowl of a temple: a wide stone bowl on two steps, heaped with ash, a faint red glow under its belly. The
/// second look has a piece broken out of its rim and its ash spilled down the step.
/// </summary>
internal static class BowlPainter
{
    public const int Width = 72;
    public const int Height = 48;
    public const int AnchorX = 36;
    public const int Foot = 44;

    public static void Paint(CellSketch<RuinInk> s, int look)
    {
        ArgumentNullException.ThrowIfNull(s);
        bool broken = look != 0;

        RuinMasonry.Stone(s, new(5, 45), new(6, 39), new(9, 37), new(63, 37), new(66, 39), new(67, 45));
        RuinMasonry.Courses(s, 4, 68, 45, [41], block: 19);
        s.Seal();
        RuinMasonry.Stone(s, new(13, 38), new(14, 33), new(17, 31), new(55, 31), new(58, 33), new(59, 38));
        s.Seal();

        // A short thick foot, and the shadow of the belly on the upper step with the glow low in it.
        s.Poly(RuinInk.Band, new(15, 32), new(22, 27), new(50, 27), new(57, 32));
        s.Settle();
        for (int x = 17; x < 56; x++)
        {
            s.Dot(x, 31, CellHash.Value(x, 7) < 0.55f ? RuinInk.EmberDeep : RuinInk.Band);
            if (x is > 24 and < 48 && CellHash.Value(x, 11) < 0.4f)
            {
                s.Dot(x, 30, RuinInk.EmberDeep);
            }
        }

        s.Settle();
        RuinMasonry.Stone(s, new(21, 33), new(23, 27), new(49, 27), new(51, 33));
        s.Seal();

        // The belly, broad and deep.
        RuinMasonry.Stone(s,
            new(6, 15), new(66, 15), new(65, 21), new(61, 26), new(54, 29), new(45, 30), new(27, 30), new(18, 29), new(11, 26), new(7, 21));
        for (int x = 6; x < 67; x++)
        {
            s.Mark(x, 23, RuinInk.Band);
            s.Mark(x, 24, RuinInk.Band);
            s.Mark(x, 25, RuinInk.StoneLit);
        }

        RuinMasonry.RootFlame(s, 36, 19, ember: true);
        RuinMasonry.Growth(s, 9, 20, 6, 9);
        s.Seal();

        // The thick rim, seen from above, and the ash heaped high in it.
        s.Ellipse(36, 15, 32, 7, RuinInk.StoneLit);
        s.Bevel(RuinInk.StoneLit, RuinInk.StonePale, RuinInk.Stone);
        s.Seal();
        s.Ellipse(36, 15, 27, 4, RuinInk.Hollow);
        s.Settle();
        s.Poly(RuinInk.Ash, new(11, 16), new(16, 12), new(23, 10), new(28, 5), new(34, 3), new(39, 4), new(45, 8), new(52, 9), new(57, 13), new(61, 16), new(50, 19), new(22, 19));
        s.Bevel(RuinInk.Ash, RuinInk.AshLit, RuinInk.Ash);
        s.Line(RuinInk.Soot, new Vector2(30, 9), new Vector2(38, 14), 2);
        s.Line(RuinInk.AshLit, new Vector2(19, 15), new Vector2(26, 12));
        s.Line(RuinInk.Soot, new Vector2(44, 15), new Vector2(54, 14));
        s.Seal(RuinInk.Soot);
        foreach (Vector2 coal in (ReadOnlySpan<Vector2>)[new(33, 12), new(34, 13), new(47, 16), new(25, 16)])
        {
            s.Dot((int)coal.X, (int)coal.Y, RuinInk.EmberDeep);
        }

        s.Dot(34, 12, RuinInk.Ember);
        s.Settle();

        if (broken)
        {
            // A wedge is gone from the right of the rim; the ash ran out over both steps.
            s.Poly(RuinInk.Hollow, new(47, 18), new(51, 27), new(55, 23), new(58, 25), new(63, 17), new(56, 15));
            s.Seal();
            s.Poly(RuinInk.Ash, new(50, 20), new(55, 23), new(58, 30), new(61, 37), new(68, 41), new(65, 44), new(49, 43), new(53, 37), new(53, 28));
            s.Bevel(RuinInk.Ash, RuinInk.AshLit, RuinInk.Ash, 1);
            s.Seal(RuinInk.Soot);
            RuinMasonry.Fallen(s, 60, 46, 11, 8, 2);
            RuinMasonry.Fallen(s, 52, 47, 6, 4);
        }
    }
}
