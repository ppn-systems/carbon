// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.SeaPlaces;

/// <summary>
/// Paints an old stone temple that went under (ADR-211 D2): a colonnade with what is left of its gable, a round house of
/// columns about a statue, or a great gate at the end of a paved way.
/// </summary>
internal static class TemplePainter
{
    public const int Width = 200;

    public const int Height = 160;

    /// <summary>The cell of the picture that lies on the middle of the anchor's tile.</summary>
    public const int AnchorX = 100;

    public const int AnchorY = 94;

    /// <summary>How many different temples there are.</summary>
    public const int Layouts = 3;

    public static void Paint(SeaSketch sketch, int layout)
    {
        ArgumentNullException.ThrowIfNull(sketch);

        // The gables and the arch stand above the rows the rest is measured from.
        sketch.Down = 12;
        switch (layout)
        {
            case 0:
                Colonnade(sketch);
                break;
            case 1:
                Round(sketch);
                break;
            default:
                Gate(sketch);
                break;
        }
    }

    private static void Colonnade(SeaSketch sketch)
    {
        SeaBedPieces.Drift(sketch, 100, 104, 98, 16);

        // The floor on its two steps.
        Platform(sketch, 24, 46, 176, 94, 9);
        Steps(sketch, 84, 95, 34);

        // The back row, the gable still on the western pair.
        Column(sketch, 42, 60, 46, broken: false);
        Column(sketch, 70, 60, 46, broken: false);
        Column(sketch, 98, 58, 24, broken: true);
        Column(sketch, 130, 60, 46, broken: false);
        Column(sketch, 158, 60, 14, broken: true);
        Beam(sketch, new Vector2(32, 9), new Vector2(82, 9), 7);
        Gable(sketch, 32, 82, 2, 18);
        Leaning(sketch, new Vector2(122, 13), new Vector2(150, 22));

        Altar(sketch, 98, 72);
        Column(sketch, 36, 88, 20, broken: true);
        Column(sketch, 166, 86, 34, broken: true);
        FallenColumn(sketch, new Vector2(116, 100), new Vector2(150, 110));
        Drum(sketch, 164, 112);
        Drum(sketch, 58, 108);
        Block(sketch, 20, 100, 13, 9);
        Block(sketch, 70, 112, 9, 6);

        SeaBedPieces.Weed(sketch, 14, 96, 17);
        SeaBedPieces.Weed(sketch, 184, 94, 20);
        SeaBedPieces.Weed(sketch, 60, 80, 9);
        SeaBedPieces.Coral(sketch, 180, 108, plum: false);
        SeaBedPieces.Coral(sketch, 26, 114, plum: true);
        SeaBedPieces.Rock(sketch, 190, 102, 6, 5);
        Crust(sketch);
    }

    private static void Round(SeaSketch sketch)
    {
        SeaBedPieces.Drift(sketch, 100, 100, 96, 22);

        // A drum of two courses under a round floor.
        Disc(sketch, 100, 82, 82, 42, SeaInk.StoneDeep, 9);
        Disc(sketch, 100, 80, 74, 37, SeaInk.StoneDark, 3);
        sketch.Ellipse(100, 80, 58, 28, SeaInk.StoneDark);
        sketch.Ellipse(100, 80, 55, 26, SeaInk.Stone);
        sketch.Ellipse(100, 80, 34, 16, SeaInk.StoneDark);
        sketch.Ellipse(100, 80, 31, 14, SeaInk.StoneLit);
        sketch.Settle();
        for (int i = 0; i < 12; i++)
        {
            float turn = i * MathF.Tau / 12f;
            Vector2 ray = new(MathF.Cos(turn), MathF.Sin(turn));
            sketch.Line(SeaInk.StoneDark, new Vector2(100, 80) + new Vector2(ray.X * 34f, ray.Y * 16f), new Vector2(100, 80) + new Vector2(ray.X * 72f, ray.Y * 35f));
        }

        sketch.Settle();

        Column(sketch, 70, 52, 40, broken: false);
        Column(sketch, 100, 47, 40, broken: false);
        Column(sketch, 130, 52, 40, broken: false);
        Beam(sketch, new Vector2(62, 7), new Vector2(104, 2), 7);
        Beam(sketch, new Vector2(104, 2), new Vector2(138, 7), 7);
        Column(sketch, 40, 68, 30, broken: true);
        Column(sketch, 160, 68, 40, broken: false);
        Statue(sketch, 100, 86);
        Column(sketch, 36, 94, 16, broken: true);
        Column(sketch, 166, 94, 11, broken: true);
        Column(sketch, 66, 112, 22, broken: true);
        Column(sketch, 138, 112, 8, broken: true);
        FallenColumn(sketch, new Vector2(150, 108), new Vector2(182, 92));
        Head(sketch, 126, 98);
        Drum(sketch, 20, 108);
        Block(sketch, 92, 120, 11, 7);

        SeaBedPieces.Weed(sketch, 14, 90, 16);
        SeaBedPieces.Weed(sketch, 188, 80, 18);
        SeaBedPieces.Weed(sketch, 74, 66, 9);
        SeaBedPieces.Coral(sketch, 44, 116, plum: false);
        SeaBedPieces.Coral(sketch, 170, 112, plum: true);
        SeaBedPieces.Rock(sketch, 182, 108, 7, 5);
        Crust(sketch);
    }

    private static void Gate(SeaSketch sketch)
    {
        SeaBedPieces.Drift(sketch, 100, 102, 96, 16);
        Platform(sketch, 32, 56, 168, 82, 8);
        Way(sketch);
        Steps(sketch, 82, 83, 38);

        Pylon(sketch, 56, 74, 58);
        Pylon(sketch, 144, 74, 58);

        // The arch still springs from the western side; the rest of it has come down.
        for (int i = 0; i < 9; i++)
        {
            if (i is 6 or 7)
            {
                continue;
            }

            float from = MathF.PI + (i * MathF.PI / 9f);
            float to = MathF.PI + ((i + 1) * MathF.PI / 9f);
            Vector2 centre = new(100, 36);
            sketch.Poly(
                i == 4 ? SeaInk.StonePale : SeaInk.StoneLit,
                centre + new Vector2(MathF.Cos(from) * 34f, MathF.Sin(from) * 30f), centre + new Vector2(MathF.Cos(from) * 48f, MathF.Sin(from) * 42f),
                centre + new Vector2(MathF.Cos(to) * 48f, MathF.Sin(to) * 42f), centre + new Vector2(MathF.Cos(to) * 34f, MathF.Sin(to) * 30f));
            sketch.Seal();
        }

        sketch.Ellipse(100, 1, 4, 3, SeaInk.Gold);
        sketch.Seal();

        Block(sketch, 118, 72, 14, 9);
        Block(sketch, 98, 84, 11, 7);
        Obelisk(sketch, 24, 96, 40);
        FallenColumn(sketch, new Vector2(146, 98), new Vector2(180, 108));
        Stub(sketch, 176, 90);
        Drum(sketch, 60, 110);
        Head(sketch, 140, 116);

        SeaBedPieces.Weed(sketch, 14, 100, 14);
        SeaBedPieces.Weed(sketch, 188, 96, 18);
        SeaBedPieces.Weed(sketch, 44, 82, 11);
        SeaBedPieces.Coral(sketch, 40, 112, plum: true);
        SeaBedPieces.Coral(sketch, 164, 116, plum: false);
        SeaBedPieces.Rock(sketch, 188, 112, 6, 4);
        Crust(sketch);
    }

    // A paved floor seen from above with its front face under it.
    private static void Platform(SeaSketch sketch, int left, int top, int right, int bottom, int face)
    {
        sketch.Poly(SeaInk.Stone, new(left + 6, top), new(right - 6, top), new(right, bottom), new(left, bottom));
        sketch.Seal();
        for (int y = top + 9; y < bottom - 3; y += 10)
        {
            sketch.Rect(left + 3, y, right - left - 6, 1, SeaInk.StoneDark);
            int shift = (y - top) / 10 % 2 * 9;
            for (int x = left + 14 + shift; x < right - 8; x += 19)
            {
                sketch.Rect(x, y - 8, 1, 8, SeaInk.StoneDark);
            }
        }

        sketch.Rect(left + 7, top + 1, right - left - 14, 2, SeaInk.StoneLit);
        sketch.Settle();
        sketch.Rect(left, bottom, right - left + 1, face, SeaInk.StoneDark);
        sketch.Rect(left, bottom, right - left + 1, 2, SeaInk.StonePale);
        sketch.Rect(left, bottom + face - 2, right - left + 1, 2, SeaInk.StoneDeep);
        for (int x = left + 12; x < right - 4; x += 17)
        {
            sketch.Rect(x, bottom + 2, 1, face - 4, SeaInk.StoneDeep);
        }

        sketch.Seal();
    }

    private static void Steps(SeaSketch sketch, int left, int top, int width)
    {
        for (int step = 0; step < 3; step++)
        {
            int x = left - (step * 3);
            int w = width + (step * 6);
            sketch.Rect(x, top + (step * 5), w, 3, SeaInk.StoneLit);
            sketch.Rect(x, top + (step * 5) + 3, w, 2, SeaInk.StoneDeep);
        }

        sketch.Seal();
    }

    // A fluted column on its base, with a capital when whole and a slanting break when not.
    private static void Column(SeaSketch sketch, int x, int foot, int tall, bool broken)
    {
        sketch.Rect(x - 9, foot - 2, 19, 5, SeaInk.StoneLit);
        sketch.Rect(x - 9, foot + 1, 19, 2, SeaInk.StoneDark);
        sketch.Seal();
        int top = foot - 2 - tall;
        for (int i = -6; i <= 6; i++)
        {
            SeaInk ink = i < -3 ? SeaInk.StonePale : i < 0 ? SeaInk.StoneLit : i < 3 ? SeaInk.Stone : SeaInk.StoneDark;
            if (i is -2 or 2)
            {
                ink = SeaInk.StoneDark;
            }

            int cut = broken ? (int)MathF.Round((i * ((x % 2) == 0 ? 0.55f : -0.55f)) + (CellHash.Value(x + (i / 2), 11) * 4f)) : 0;
            sketch.Rect(x + i, top + cut, 1, tall - cut, ink);
        }

        if (tall > 18)
        {
            sketch.Rect(x - 6, foot - 2 - (tall / 2), 13, 1, SeaInk.StoneDeep);
        }

        sketch.Seal();
        if (!broken)
        {
            sketch.Rect(x - 8, top - 3, 17, 4, SeaInk.StoneLit);
            sketch.Rect(x - 10, top - 6, 21, 3, SeaInk.StonePale);
            sketch.Rect(x - 8, top, 17, 1, SeaInk.StoneDark);
            sketch.Seal();
        }
    }

    private static void Beam(SeaSketch sketch, Vector2 from, Vector2 to, int thick)
    {
        sketch.Poly(SeaInk.StoneLit, from, to, to + new Vector2(0, thick), from + new Vector2(0, thick));
        sketch.Seal();
        sketch.Line(SeaInk.StonePale, from + new Vector2(1, 1), to + new Vector2(-1, 1));
        sketch.Line(SeaInk.StoneDark, from + new Vector2(1, thick - 2), to + new Vector2(-1, thick - 2));
        Vector2 along = to - from;
        for (float at = 8f; at < along.X - 3f; at += 9f)
        {
            Vector2 on = from + (along * (at / along.X));
            sketch.Rect((int)on.X, (int)on.Y + 2, 2, thick - 4, SeaInk.Gold);
        }

        sketch.Settle();
    }

    private static void Gable(SeaSketch sketch, int left, int right, int top, int foot)
    {
        _ = foot;
        int middle = (left + right) / 2;
        sketch.Poly(SeaInk.Stone, new(left, 9), new(middle, top - 9), new(middle + 12, top - 4), new(middle + 7, top), new(middle + 16, 3), new(middle + 12, 9));
        sketch.Seal();
        sketch.Line(SeaInk.StonePale, new Vector2(left + 3, 8), new Vector2(middle, top - 8), 2);
        sketch.Ellipse(middle - 2, 3, 3, 3, SeaInk.Gold);
        sketch.Settle();
    }

    // A piece of the beam that slid off one column and hangs on it.
    private static void Leaning(SeaSketch sketch, Vector2 from, Vector2 to) => Beam(sketch, from, to, 7);

    private static void Altar(SeaSketch sketch, int x, int y)
    {
        sketch.Rect(x - 16, y - 8, 33, 8, SeaInk.StonePale);
        sketch.Rect(x - 13, y, 27, 9, SeaInk.Stone);
        sketch.Rect(x - 13, y + 7, 27, 2, SeaInk.StoneDeep);
        sketch.Seal();
        sketch.Rect(x - 9, y + 2, 19, 4, SeaInk.StoneDeep);
        sketch.Rect(x - 7, y + 3, 3, 2, SeaInk.Gold);
        sketch.Rect(x - 1, y + 3, 3, 2, SeaInk.Gold);
        sketch.Rect(x + 5, y + 3, 3, 2, SeaInk.Gold);
        sketch.Settle();
        sketch.Ellipse(x, y - 6, 8, 3, SeaInk.Gold);
        sketch.Ellipse(x, y - 7, 6, 2, SeaInk.StoneDeep);
        sketch.Seal();
    }

    // A robed figure on its plinth, the head gone.
    private static void Statue(SeaSketch sketch, int x, int foot)
    {
        sketch.Rect(x - 14, foot - 8, 29, 10, SeaInk.Stone);
        sketch.Rect(x - 16, foot - 11, 33, 4, SeaInk.StonePale);
        sketch.Rect(x - 14, foot, 29, 2, SeaInk.StoneDeep);
        sketch.Seal();
        sketch.Poly(SeaInk.StoneLit, new(x - 6, foot - 36), new(x + 6, foot - 36), new(x + 11, foot - 11), new(x - 11, foot - 11));
        sketch.Seal();
        sketch.Line(SeaInk.StoneDark, new Vector2(x - 2, foot - 30), new Vector2(x - 5, foot - 12), 2);
        sketch.Line(SeaInk.StoneDark, new Vector2(x + 3, foot - 28), new Vector2(x + 5, foot - 12), 2);
        sketch.Settle();
        sketch.Line(SeaInk.StoneLit, new Vector2(x - 6, foot - 33), new Vector2(x - 13, foot - 23), 4);
        sketch.Line(SeaInk.StoneLit, new Vector2(x + 6, foot - 33), new Vector2(x + 12, foot - 40), 4);
        sketch.Seal();
        sketch.Line(SeaInk.Gold, new Vector2(x + 13, foot - 50), new Vector2(x + 13, foot - 20), 2);
        sketch.Line(SeaInk.Gold, new Vector2(x + 9, foot - 49), new Vector2(x + 17, foot - 49), 2);
        sketch.Rect(x + 8, foot - 55, 2, 6, SeaInk.Gold);
        sketch.Rect(x + 12, foot - 57, 2, 8, SeaInk.GoldLit);
        sketch.Rect(x + 16, foot - 55, 2, 6, SeaInk.Gold);
        sketch.Seal();
        sketch.Rect(x - 3, foot - 39, 7, 3, SeaInk.StonePale);
        sketch.Seal();
    }

    // A fallen head on its side: curls, a band about the brow, a long nose.
    private static void Head(SeaSketch sketch, int x, int y)
    {
        sketch.Ellipse(x, y, 10, 8, SeaInk.StoneLit);
        sketch.Seal();
        for (int curl = 0; curl < 5; curl++)
        {
            sketch.Ellipse(x + 2 + (curl * 2) - (curl * curl / 4), y - 7 + (curl * 3), 3, 2, SeaInk.StoneDark);
            sketch.Seal(SeaInk.StoneDeep);
        }

        sketch.Line(SeaInk.Gold, new Vector2(x - 1, y - 8), new Vector2(x + 5, y + 6), 2);
        sketch.Line(SeaInk.StoneDeep, new Vector2(x - 6, y - 3), new Vector2(x - 3, y - 2));
        sketch.Line(SeaInk.StoneDeep, new Vector2(x - 7, y + 3), new Vector2(x - 4, y + 4));
        sketch.Line(SeaInk.StonePale, new Vector2(x - 5, y), new Vector2(x - 9, y + 2), 2);
        sketch.Line(SeaInk.StoneDark, new Vector2(x - 3, y + 5), new Vector2(x - 1, y + 6));
        sketch.Settle();
    }

    private static void FallenColumn(SeaSketch sketch, Vector2 from, Vector2 to)
    {
        Vector2 along = to - from;
        for (int piece = 0; piece < 3; piece++)
        {
            Vector2 a = from + (along * (piece * 0.35f));
            Vector2 b = from + (along * ((piece * 0.35f) + 0.28f));
            a.Y += piece == 1 ? 2 : 0;
            b.Y += piece == 1 ? 2 : 0;
            sketch.Line(SeaInk.Stone, a, b, 10);
            sketch.Line(SeaInk.StonePale, a - new Vector2(0, 3), b - new Vector2(0, 3), 3);
            sketch.Line(SeaInk.StoneDark, a + new Vector2(0, 3), b + new Vector2(0, 3), 2);
            sketch.Seal();
        }

        sketch.Ellipse((int)from.X, (int)from.Y, 4, 5, SeaInk.StoneLit);
        sketch.Ellipse((int)from.X, (int)from.Y, 2, 2, SeaInk.StoneDark);
        sketch.Seal();
    }

    private static void Drum(SeaSketch sketch, int x, int y)
    {
        sketch.Rect(x - 7, y - 4, 15, 8, SeaInk.Stone);
        sketch.Ellipse(x, y + 4, 7, 3, SeaInk.StoneDark);
        sketch.Rect(x - 5, y - 2, 2, 9, SeaInk.StoneLit);
        sketch.Rect(x + 3, y - 2, 2, 9, SeaInk.StoneDeep);
        sketch.Ellipse(x, y - 4, 7, 3, SeaInk.StonePale);
        sketch.Ellipse(x, y - 4, 2, 1, SeaInk.StoneDark);
        sketch.Seal();
    }

    private static void Block(SeaSketch sketch, int x, int y, int width, int height)
    {
        sketch.Poly(SeaInk.StonePale, new(x, y), new(x + width, y - 3), new(x + width + 3, y + 1), new(x + 3, y + 4));
        sketch.Poly(SeaInk.Stone, new(x, y), new(x + 3, y + 4), new(x + 3, y + 4 + height), new(x, y + height));
        sketch.Poly(SeaInk.StoneDark, new(x + 3, y + 4), new(x + width + 3, y + 1), new(x + width + 3, y + 1 + height), new(x + 3, y + 4 + height));
        sketch.Seal();
    }

    private static void Disc(SeaSketch sketch, int cx, int cy, int rx, int ry, SeaInk side, int thick)
    {
        sketch.Ellipse(cx, cy + thick, rx, ry, side);
        sketch.Rect(cx - rx, cy, (2 * rx) + 1, thick, side);
        sketch.Seal();
        sketch.Ellipse(cx, cy, rx, ry, SeaInk.StoneLit);
        sketch.Ellipse(cx, cy + 1, rx - 3, ry - 2, SeaInk.Stone);
        sketch.Settle();
        for (int x = -rx + 9; x < rx - 4; x += 13)
        {
            int y = cy + (int)MathF.Round(ry * MathF.Sqrt(MathF.Max(0f, 1f - (x * x / (float)(rx * rx))))) + 2;
            sketch.Rect(cx + x, y, 1, thick - 2, SeaInk.StoneDeep);
        }

        sketch.Settle();
    }

    // Flagstones from the gate down to the open bed: heaved, cracked and half under the sand.
    private static void Way(SeaSketch sketch)
    {
        Flag(sketch, new(80, 100), new(97, 101), new(96, 108), new(78, 107));
        Flag(sketch, new(100, 100), new(119, 100), new(121, 109), new(101, 108));
        Flag(sketch, new(73, 110), new(90, 111), new(87, 119), new(72, 117));
        Flag(sketch, new(93, 112), new(108, 110), new(110, 121), new(94, 122));
        Flag(sketch, new(113, 113), new(124, 112), new(128, 118), new(114, 121));
        Flag(sketch, new(81, 124), new(91, 123), new(89, 129), new(78, 128));
        Flag(sketch, new(106, 125), new(121, 127), new(117, 133), new(104, 131));
        SeaBedPieces.Drift(sketch, 76, 121, 12, 3);
        SeaBedPieces.Drift(sketch, 122, 122, 14, 4);
    }

    private static void Flag(SeaSketch sketch, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        sketch.Poly(SeaInk.Stone, a, b, c, d);
        sketch.Seal();
        sketch.Line(SeaInk.StoneLit, a + new Vector2(1, 1), b + new Vector2(-1, 1), 2);
        sketch.Line(SeaInk.StoneDark, Vector2.Lerp(a, b, 0.6f) + new Vector2(0, 2), Vector2.Lerp(d, c, 0.45f));
        sketch.Settle();
    }

    private static void Pylon(SeaSketch sketch, int x, int foot, int tall)
    {
        int top = foot - tall;
        sketch.Rect(x - 15, foot - 4, 31, 8, SeaInk.StoneLit);
        sketch.Rect(x - 15, foot + 2, 31, 2, SeaInk.StoneDeep);
        sketch.Seal();
        sketch.Poly(SeaInk.Stone, new(x - 11, top + 18), new(x + 12, top + 18), new(x + 13, foot - 4), new(x - 12, foot - 4));
        sketch.Rect(x - 11, top + 18, 6, tall - 22, SeaInk.StoneLit);
        sketch.Rect(x + 6, top + 18, 6, tall - 22, SeaInk.StoneDark);
        for (int y = top + 28; y < foot - 6; y += 10)
        {
            sketch.Rect(x - 11, y, 23, 1, SeaInk.StoneDeep);
            sketch.Rect(x + (y / 10 % 2 == 0 ? -4 : 3), y - 9, 1, 9, SeaInk.StoneDeep);
        }

        sketch.Seal();
        sketch.Rect(x - 13, top + 13, 27, 5, SeaInk.StonePale);
        sketch.Rect(x - 16, top + 8, 33, 5, SeaInk.StoneLit);
        sketch.Rect(x - 16, top + 12, 33, 1, SeaInk.StoneDark);
        sketch.Seal();
        sketch.Ellipse(x, foot - 22, 4, 5, SeaInk.StoneDeep);
        sketch.Ellipse(x, foot - 22, 2, 3, SeaInk.Gold);
        sketch.Settle();
    }

    private static void Obelisk(SeaSketch sketch, int x, int foot, int tall)
    {
        sketch.Rect(x - 8, foot - 3, 17, 6, SeaInk.StoneLit);
        sketch.Seal();
        sketch.Poly(SeaInk.Stone, new(x - 5, foot - 3), new(x - 3, foot - tall), new(x + 1, foot - tall - 7), new(x + 4, foot - tall), new(x + 6, foot - 3));
        sketch.Poly(SeaInk.StoneLit, new(x - 5, foot - 3), new(x - 3, foot - tall), new(x + 1, foot - tall - 7), new(x, foot - 3));
        sketch.Seal();
        for (int y = foot - tall + 6; y < foot - 8; y += 7)
        {
            sketch.Rect(x - 1, y, 3, 3, SeaInk.StoneDeep);
        }

        sketch.Settle();
    }

    private static void Stub(SeaSketch sketch, int x, int foot) => Column(sketch, x, foot, 12, broken: true);

    private static void Crust(SeaSketch sketch)
    {
        sketch.Mottle(SeaInk.StoneDeep, SeaInk.Weed, 0.14f, 5, 3);
        sketch.Mottle(SeaInk.Stone, SeaInk.WeedLit, 0.02f, 6, 4);
        sketch.Mottle(SeaInk.StoneDark, SeaInk.Weed, 0.07f, 7, 3);
    }
}
