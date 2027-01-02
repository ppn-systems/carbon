// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Cells;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>
/// The hearth of a home: a broken gable and its chimney over a cold fire, a fan of soot above the mouth and an iron pot
/// still hanging. Three tiles wide; the second look lost the other shoulder and its pot lies on the floor.
/// </summary>
internal static class HearthPainter
{
    public const int Width = 72;
    public const int Height = 78;
    public const int AnchorX = 36;
    public const int Foot = 74;

    public static void Paint(CellSketch<RuinInk> s, int look)
    {
        ArgumentNullException.ThrowIfNull(s);
        bool other = look != 0;

        // The chimney stands behind the gable: tapering, broken at the top.
        if (other)
        {
            RuinMasonry.Stone(s, new(16, 52), new(19, 22), new(22, 19), new(24, 24), new(29, 17), new(31, 27), new(34, 30), new(35, 52));
        }
        else
        {
            RuinMasonry.Stone(s, new(26, 52), new(29, 7), new(32, 4), new(36, 4), new(38, 9), new(42, 8), new(45, 6), new(47, 14), new(49, 52));
        }

        RuinMasonry.Courses(s, 14, 50, 52, [38, 26, 16]);
        s.Seal();

        // The gable, heavy in its shoulders and broken on one side.
        Vector2[] gable = other
            ?
            [
                new(6, 74), new(8, 40), new(12, 34), new(20, 30), new(30, 26), new(36, 27), new(38, 35), new(44, 36), new(45, 44),
                new(52, 45), new(54, 54), new(63, 58), new(65, 74),
            ]
            :
            [
                new(6, 74), new(8, 42), new(11, 36), new(18, 31), new(27, 27), new(36, 24), new(43, 29), new(48, 28), new(49, 36),
                new(55, 35), new(56, 45), new(62, 47), new(65, 74),
            ];
        RuinMasonry.Stone(s, gable);
        RuinMasonry.Courses(s, 4, 68, 74, [67, 50, 40, 32]);
        RuinMasonry.Band(s, 4, 68, Foot);
        s.Seal();

        // The mouth of the hearth: a deep arch of wedge stones with a heavy lintel.
        RuinMasonry.Stone(s,
            new(17, 74), new(17, 54), new(20, 47), new(26, 43), new(36, 41), new(46, 43), new(52, 47), new(55, 54), new(55, 74));
        foreach (int joint in (ReadOnlySpan<int>)[-3, -2, -1, 0, 1, 2, 3])
        {
            Vector2 heart = new(36, 62);
            Vector2 ray = new(MathF.Sin(joint * 0.42f), -MathF.Cos(joint * 0.42f));
            s.Line(RuinInk.StoneShade, heart + (ray * 13f), heart + (ray * 20f));
        }

        s.Seal();
        RuinMasonry.Stone(s, new(29, 40), new(43, 40), new(41, 53), new(31, 53));
        RuinMasonry.RootFlame(s, 36, 41, ember: false);
        s.Seal();
        s.Poly(RuinInk.Hollow, new(23, 72), new(23, 60), new(26, 55), new(31, 53), new(41, 53), new(46, 55), new(49, 60), new(49, 72));
        s.Settle();

        // Soot rose from the mouth and stayed in the stone: a shade that climbs in tongues, black only over the arch.
        Smudge(s, RuinInk.StoneShade,
            new(22, 47), new(20, 37), new(24, 39), new(25, 27), new(31, 34), new(35, 17), new(39, 31), new(45, 24), new(46, 36),
            new(52, 35), new(50, 47), new(36, 41));
        Smudge(s, RuinInk.Band, new(26, 45), new(27, 35), new(32, 38), new(36, 27), new(40, 38), new(45, 34), new(46, 45), new(36, 41));
        Smudge(s, RuinInk.Soot, new(29, 43), new(34, 37), new(36, 33), new(39, 39), new(43, 43), new(36, 41));

        // Cold ash, heaped, with two burnt sticks.
        s.Poly(RuinInk.Ash, new(25, 72), new(27, 68), new(32, 66), new(36, 67), new(41, 64), new(46, 68), new(48, 72));
        s.Bevel(RuinInk.Ash, RuinInk.AshLit, RuinInk.Ash, 1);
        s.Line(RuinInk.WoodShade, new Vector2(29, 70), new Vector2(40, 65), 2);
        s.Line(RuinInk.Soot, new Vector2(35, 66), new Vector2(45, 70), 2);
        s.Seal();

        if (other)
        {
            Pot(s, 61, 67, tipped: true);
        }
        else
        {
            s.Line(RuinInk.Iron, new Vector2(36, 53), new Vector2(36, 57), 1);
            s.Line(RuinInk.IronShade, new Vector2(31, 60), new Vector2(36, 56));
            s.Line(RuinInk.IronShade, new Vector2(41, 60), new Vector2(36, 56));
            s.Settle();
            Pot(s, 36, 60, tipped: false);
        }

        // The sill before the fire.
        RuinMasonry.Stone(s, new(15, 75), new(17, 71), new(55, 71), new(57, 75));
        s.Mark(33, 72, RuinInk.StoneShade);
        s.Mark(34, 73, RuinInk.StoneShade);
        s.Seal();

        if (other)
        {
            RuinMasonry.Fallen(s, 52, 76, 13, 11, 2);
            RuinMasonry.Fallen(s, 44, 77, 10, 6, -1);
        }
        else
        {
            RuinMasonry.Fallen(s, 55, 76, 14, 10, -1);
            RuinMasonry.Fallen(s, 50, 77, 9, 6, 1);
        }
    }

    // Laid on stone alone, its edge broken into cells so that no line of it is straight.
    private static void Smudge(CellSketch<RuinInk> s, RuinInk ink, params ReadOnlySpan<Vector2> points)
    {
        s.Poly(ink, points);
        for (int y = 14; y < 48; y++)
        {
            for (int x = 18; x < 55; x++)
            {
                if (CellHash.Value(x / 2, y + 31) < 0.16f)
                {
                    s.Mark(x, y, RuinInk.None);
                }
            }
        }

        s.SettleOver();
    }

    // A round iron pot under a rim, lit on its upper left.
    private static void Pot(CellSketch<RuinInk> s, int cx, int top, bool tipped)
    {
        s.Poly(RuinInk.Iron,
            new(cx - 4, top + 1), new(cx + 5, top + 1), new(cx + 7, top + 5), new(cx + 5, top + 8), new(cx + 2, top + 9),
            new(cx - 2, top + 9), new(cx - 5, top + 8), new(cx - 6, top + 5));
        s.Bevel(RuinInk.Iron, RuinInk.Iron, RuinInk.IronShade);
        s.Rect(cx - 5, top, 11, 2, RuinInk.IronLit);
        if (tipped)
        {
            s.Rect(cx - 3, top + 1, 7, 2, RuinInk.Hollow);
        }

        s.Dot(cx - 3, top + 3, RuinInk.IronLit);
        s.Dot(cx - 4, top + 4, RuinInk.IronLit);
        s.Seal();
    }
}
