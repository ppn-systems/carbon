// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Cells;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>
/// The shelter of miners who live: wood, rope and cloth. The first look is a canvas lean-to with a bedroll and a crate
/// under it, the second a hide tent that has come down over its poles.
/// </summary>
internal static class ShelterPainter
{
    public const int Width = 76;
    public const int Height = 48;
    public const int AnchorX = 38;
    public const int Foot = 44;

    public static void Paint(CellSketch<RuinInk> s, int look)
    {
        ArgumentNullException.ThrowIfNull(s);
        s.Across = 2;
        if (look == 0)
        {
            LeanTo(s);
        }
        else
        {
            Fallen(s);
        }
    }

    private static void LeanTo(CellSketch<RuinInk> s)
    {
        // The shade under the roof and what lies in it.
        s.Poly(RuinInk.Hollow, new(9, 16), new(48, 24), new(62, 40), new(10, 42));
        s.Settle();
        s.Poly(RuinInk.Cloth, new(17, 42), new(18, 35), new(22, 33), new(42, 35), new(45, 38), new(45, 42));
        s.Bevel(RuinInk.Cloth, RuinInk.ClothLit, RuinInk.ClothShade);
        s.Rect(25, 34, 2, 8, RuinInk.Rope);
        s.Rect(37, 35, 2, 7, RuinInk.Rope);
        s.Seal();
        Crate(s, 47, 33, 10, 10);
        Pole(s, new(11, 10), new(11, 43));
        Pole(s, new(36, 17), new(36, 30));

        // The canvas, up on two poles at the left and pegged to the ground at the right, sagging between.
        s.Poly(RuinInk.Cloth,
            new(3, 13), new(9, 6), new(16, 9), new(25, 13), new(34, 13), new(45, 18), new(54, 23), new(62, 31), new(69, 43),
            new(60, 41), new(54, 35), new(47, 33), new(41, 28), new(33, 27), new(26, 22), new(18, 22), new(11, 17), new(5, 19));
        s.Bevel(RuinInk.Cloth, RuinInk.ClothLit, RuinInk.ClothShade);
        foreach ((Vector2 from, Vector2 to) in (ReadOnlySpan<(Vector2, Vector2)>)
            [(new(16, 10), new(20, 22)), (new(34, 14), new(34, 26)), (new(52, 22), new(49, 33))])
        {
            s.Line(RuinInk.ClothShade, from, to);
            s.Line(RuinInk.ClothLit, from + new Vector2(1, 0), to + new Vector2(1, 0));
        }

        // One patch.
        s.Rect(22, 14, 8, 6, RuinInk.WoodLit);
        s.Dot(22, 14, RuinInk.Rope);
        s.Dot(29, 14, RuinInk.Rope);
        s.Dot(22, 19, RuinInk.Rope);
        s.Dot(29, 19, RuinInk.Rope);
        s.Seal();
        Pole(s, new(9, 4), new(9, 9));

        s.Line(RuinInk.Rope, new Vector2(4, 16), new Vector2(2, 43));
        s.Settle();
        Pole(s, new(2, 41), new(2, 45));
        Pole(s, new(70, 40), new(70, 45));
    }

    private static void Fallen(CellSketch<RuinInk> s)
    {
        Pole(s, new(20, 40), new(36, 5));
        Pole(s, new(44, 36), new(27, 9));

        // The hide lies in folds where it came down, one end still held up.
        s.Poly(RuinInk.Wood,
            new(5, 43), new(9, 33), new(17, 28), new(24, 17), new(31, 13), new(35, 23), new(43, 27), new(52, 25), new(60, 32),
            new(68, 38), new(66, 43), new(52, 45), new(37, 42), new(22, 45));
        s.Bevel(RuinInk.Wood, RuinInk.WoodLit, RuinInk.WoodShade);
        foreach ((Vector2 from, Vector2 to) in (ReadOnlySpan<(Vector2, Vector2)>)
            [(new(30, 16), new(20, 40)), (new(32, 18), new(38, 39)), (new(50, 27), new(44, 41)), (new(51, 27), new(63, 40))])
        {
            s.Line(RuinInk.WoodShade, from, to, 2);
            s.Line(RuinInk.WoodLit, from + new Vector2(2, 0), to + new Vector2(2, 0));
        }

        s.Seal();
        s.Poly(RuinInk.Hollow, new(10, 43), new(15, 34), new(19, 43));
        s.Seal();
        for (int x = 24; x < 56; x += 6)
        {
            s.Line(RuinInk.Rope, new Vector2(x, 37), new Vector2(x + 2, 35));
        }

        s.Line(RuinInk.Rope, new Vector2(60, 33), new Vector2(70, 45));
        s.Settle();
        Crate(s, 54, 36, 9, 9);
        Pole(s, new(8, 46), new(30, 44));
    }

    private static void Pole(CellSketch<RuinInk> s, Vector2 from, Vector2 to)
    {
        s.Line(RuinInk.Wood, from, to, 3);
        s.Bevel(RuinInk.Wood, RuinInk.WoodLit, RuinInk.WoodShade, 1);
        s.Seal();
    }

    private static void Crate(CellSketch<RuinInk> s, int x, int y, int width, int height)
    {
        s.Rect(x, y, width, height, RuinInk.Wood);
        s.Bevel(RuinInk.Wood, RuinInk.WoodLit, RuinInk.WoodShade, 1);
        s.Line(RuinInk.WoodShade, new Vector2(x + 2, y + 2), new Vector2(x + width - 2, y + height - 2), 1);
        s.Rect(x, y + 2, width, 1, RuinInk.WoodShade);
        s.Seal();
    }
}
