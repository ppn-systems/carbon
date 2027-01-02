// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Cells;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>
/// A thing somebody left: a stone table set for five with four bowls fallen, or a stone shelf with one jar still on it.
/// </summary>
internal static class LeftThingPainter
{
    public const int Width = 32;
    public const int Height = 30;
    public const int AnchorX = 16;
    public const int Foot = 26;

    public static void Paint(CellSketch<RuinInk> s, int look)
    {
        ArgumentNullException.ThrowIfNull(s);
        s.Across = 1;
        if (look == 0)
        {
            Table(s);
        }
        else
        {
            Shelf(s);
        }
    }

    private static void Table(CellSketch<RuinInk> s)
    {
        RuinMasonry.Stone(s, new(7, 25), new(8, 16), new(12, 16), new(12, 25));
        s.Seal();
        RuinMasonry.Stone(s, new(18, 25), new(18, 16), new(22, 16), new(23, 25));
        s.Seal();
        RuinMasonry.Stone(s, new(3, 17), new(4, 13), new(6, 12), new(24, 12), new(26, 13), new(27, 17));
        for (int x = 5; x < 26; x++)
        {
            s.Mark(x, 13, RuinInk.StonePale);
        }

        s.Seal();

        // One stands, one lies on its side on the table, three on the floor, one of them in two halves.
        Bowl(s, 9, 9);
        s.Poly(RuinInk.Clay, new(16, 9), new(19, 8), new(21, 12), new(17, 12));
        s.Rect(18, 10, 2, 2, RuinInk.ClayShade);
        s.Seal();
        Bowl(s, 3, 24);
        s.Poly(RuinInk.Clay, new(13, 27), new(14, 23), new(19, 24), new(20, 27));
        s.Rect(15, 25, 3, 2, RuinInk.ClayShade);
        s.Seal();
        s.Poly(RuinInk.Clay, new(23, 25), new(25, 23), new(26, 26));
        s.Seal();
        s.Poly(RuinInk.Clay, new(26, 27), new(29, 24), new(29, 27));
        s.Seal();
    }

    private static void Shelf(CellSketch<RuinInk> s)
    {
        RuinMasonry.Stone(s, new(3, 26), new(4, 15), new(9, 15), new(9, 26));
        s.Seal();
        RuinMasonry.Stone(s, new(21, 26), new(21, 16), new(26, 17), new(27, 26));
        s.Seal();

        // The slab under it has slid.
        RuinMasonry.Stone(s, new(6, 21), new(7, 19), new(23, 23), new(23, 26), new(21, 26));
        s.Seal();
        RuinMasonry.Stone(s, new(1, 16), new(2, 12), new(28, 12), new(29, 16), new(2, 16));
        s.Seal();

        // The jar.
        s.Poly(RuinInk.Clay, new(9, 4), new(14, 4), new(14, 5), new(18, 8), new(17, 12), new(15, 13), new(8, 13), new(5, 9), new(9, 5));
        s.Bevel(RuinInk.Clay, RuinInk.Clay, RuinInk.ClayShade);
        s.Rect(8, 7, 1, 3, RuinInk.ClothLit);
        s.Rect(9, 3, 6, 1, RuinInk.Rope);
        s.Seal();
        s.Poly(RuinInk.Clay, new(11, 28), new(13, 25), new(17, 28));
        s.Seal();
    }

    private static void Bowl(CellSketch<RuinInk> s, int x, int y)
    {
        s.Poly(RuinInk.Clay, new(x, y), new(x + 6, y), new(x + 5, y + 3), new(x + 1, y + 3));
        s.Rect(x, y, 6, 1, RuinInk.ClothLit);
        s.Rect(x + 4, y + 1, 1, 2, RuinInk.ClayShade);
        s.Seal();
    }
}
