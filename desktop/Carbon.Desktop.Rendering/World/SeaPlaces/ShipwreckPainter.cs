// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.SeaPlaces;

/// <summary>
/// Paints a wooden ship lying heeled on the bed (ADR-211 D2), bow to the left, its deck turned toward the viewer:
/// whole with a hole in its side, broken in two, or rotted to its ribs.
/// </summary>
internal static class ShipwreckPainter
{
    public const int Width = 200;

    public const int Height = 140;

    /// <summary>The cell of the picture that lies on the middle of the anchor's tile.</summary>
    public const int AnchorX = 100;

    public const int AnchorY = 76;

    /// <summary>How many different wrecks there are.</summary>
    public const int Layouts = 3;

    public static void Paint(SeaSketch sketch, int layout)
    {
        ArgumentNullException.ThrowIfNull(sketch);
        switch (layout)
        {
            case 0:
                Whole(sketch);
                break;
            case 1:
                InTwo(sketch);
                break;
            default:
                Ribs(sketch);
                break;
        }
    }

    // Still in one piece: a mast snapped off and lying across the sand behind, the side stove in.
    private static void Whole(SeaSketch sketch)
    {
        SeaBedPieces.Drift(sketch, 100, 100, 92, 14);
        FallenMast(sketch, new Vector2(92, 52), new Vector2(34, 16), sail: true);

        SeaCurve rail = new(new(20, 46), new(52, 38), new(96, 42), new(136, 36), new(178, 24));
        SeaCurve sheer = new(new(20, 48), new(52, 62), new(96, 68), new(136, 62), new(178, 44));
        SeaCurve keel = new(new(20, 52), new(46, 84), new(96, 102), new(146, 94), new(178, 56));
        Deck(sketch, rail, sheer, 21, 177);
        Hatch(sketch, 62, 47, 16, 8);
        Hatch(sketch, 108, 49, 13, 8);
        Flank(sketch, sheer, keel, 20, 178, jagLeft: false, jagRight: false);
        Breach(sketch, 88, 82, 19, 12);
        Castle(sketch, 134, 176, sheer);
        Bowsprit(sketch, new Vector2(24, 48), new Vector2(3, 34));
        Stump(sketch, 90, 56, 24);
        Stump(sketch, 126, 52, 13);

        SeaBedPieces.Drift(sketch, 62, 102, 36, 8);
        SeaBedPieces.Drift(sketch, 146, 96, 30, 8);
        Plank(sketch, new Vector2(98, 106), new Vector2(120, 102));
        Plank(sketch, new Vector2(108, 112), new Vector2(124, 116));
        Barrel(sketch, 79, 104);
        Anchor(sketch, 24, 92);
        SeaBedPieces.Weed(sketch, 40, 94, 16);
        SeaBedPieces.Weed(sketch, 172, 88, 19);
        SeaBedPieces.Coral(sketch, 158, 103, plum: false);
        SeaBedPieces.Coral(sketch, 170, 106, plum: true);
        SeaBedPieces.Rock(sketch, 186, 98, 7, 5);
        Crust(sketch);
    }

    // Broken amidships: the bow has settled nose up, the stern has rolled away, and the keel between shows its ribs.
    private static void InTwo(SeaSketch sketch)
    {
        SeaBedPieces.Drift(sketch, 100, 100, 94, 14);
        sketch.Line(SeaInk.WoodDeep, new Vector2(62, 90), new Vector2(140, 96), 5);
        sketch.Seal();
        for (int i = 0; i < 5; i++)
        {
            Rib(sketch, 76 + (i * 12), 91 + i, 22 + (i % 2 * 7) - i, i == 3);
        }

        SeaCurve bowRail = new(new(10, 22), new(34, 24), new(58, 40), new(80, 48));
        SeaCurve bowSheer = new(new(10, 24), new(34, 44), new(58, 62), new(80, 72));
        SeaCurve bowKeel = new(new(10, 30), new(30, 66), new(54, 88), new(80, 94));
        Deck(sketch, bowRail, bowSheer, 11, 76);
        Hatch(sketch, 36, 39, 13, 7);
        Flank(sketch, bowSheer, bowKeel, 10, 76, jagLeft: false, jagRight: true);
        Bowsprit(sketch, new Vector2(14, 25), new Vector2(2, 6));
        Stump(sketch, 48, 48, 22);

        SeaCurve sternRail = new(new(122, 52), new(146, 44), new(170, 32), new(190, 22));
        SeaCurve sternSheer = new(new(122, 74), new(146, 66), new(170, 54), new(190, 40));
        SeaCurve sternKeel = new(new(122, 98), new(146, 96), new(170, 82), new(190, 52));
        Deck(sketch, sternRail, sternSheer, 126, 189);
        Flank(sketch, sternSheer, sternKeel, 124, 190, jagLeft: true, jagRight: false);
        Castle(sketch, 146, 188, sternSheer);

        FallenMast(sketch, new Vector2(126, 62), new Vector2(72, 30), sail: true);
        SeaBedPieces.Drift(sketch, 44, 96, 32, 8);
        SeaBedPieces.Drift(sketch, 160, 99, 30, 8);
        Plank(sketch, new Vector2(78, 108), new Vector2(98, 112));
        Plank(sketch, new Vector2(112, 110), new Vector2(128, 104));
        Barrel(sketch, 108, 80);
        Barrel(sketch, 66, 104);
        Anchor(sketch, 18, 84);
        SeaBedPieces.Weed(sketch, 92, 92, 15);
        SeaBedPieces.Weed(sketch, 182, 94, 18);
        SeaBedPieces.Coral(sketch, 30, 104, plum: true);
        SeaBedPieces.Rock(sketch, 44, 108, 6, 4);
        Crust(sketch);
    }

    // Rotted open: the ribs of both sides stand from the keel; the stern still holds together.
    private static void Ribs(SeaSketch sketch)
    {
        SeaBedPieces.Drift(sketch, 100, 98, 92, 16);

        // The far side's ribs, lower and darker, then the floor of the hold.
        for (int i = 0; i < 7; i++)
        {
            FarRib(sketch, 42 + (i * 14), 70 + (int)MathF.Round(5f * MathF.Sin(i * 0.5f)), 26 + (int)(9f * MathF.Sin((i + 1) * 0.4f)), i == 2);
        }

        SeaCurve floorTop = new(new(24, 66), new(60, 70), new(100, 74), new(140, 68));
        SeaCurve floorBottom = new(new(24, 68), new(60, 86), new(100, 94), new(140, 88));
        for (int x = 24; x <= 140; x++)
        {
            for (int y = (int)floorTop.At(x); y <= (int)floorBottom.At(x); y++)
            {
                sketch.Dot(x, y, (y % 5) == 0 ? SeaInk.Hollow : (x % 23) < 1 ? SeaInk.WoodDeep : SeaInk.WoodDark);
            }
        }

        sketch.Seal();
        sketch.Line(SeaInk.WoodDeep, new Vector2(30, 70), new Vector2(140, 80), 6);
        sketch.Line(SeaInk.WoodLit, new Vector2(30, 68), new Vector2(140, 78), 2);
        sketch.Seal();
        FallenMast(sketch, new Vector2(96, 78), new Vector2(30, 24), sail: true);
        for (int i = 0; i < 7; i++)
        {
            Rib(sketch, 40 + (i * 14), 82 + (int)MathF.Round(12f * MathF.Sin((i + 0.6f) * 0.45f)), 24 + (int)(8f * MathF.Sin((i + 1) * 0.4f)), i == 4);
        }

        // The stem, curving up to a carved head.
        sketch.Line(SeaInk.Wood, new Vector2(34, 82), new Vector2(20, 66), 8);
        sketch.Line(SeaInk.Wood, new Vector2(20, 66), new Vector2(18, 40), 7);
        sketch.Line(SeaInk.WoodLit, new Vector2(18, 64), new Vector2(16, 40), 2);
        sketch.Seal();
        sketch.Ellipse(21, 36, 7, 7, SeaInk.Wood);
        sketch.Ellipse(22, 37, 4, 4, SeaInk.Gold);
        sketch.Ellipse(22, 37, 2, 2, SeaInk.WoodDeep);
        sketch.Rect(17, 31, 4, 1, SeaInk.WoodPale);
        sketch.Seal();
        Bowsprit(sketch, new Vector2(20, 46), new Vector2(3, 32));

        SeaCurve sternRail = new(new(136, 46), new(158, 40), new(188, 24));
        SeaCurve sternSheer = new(new(136, 66), new(158, 60), new(188, 42));
        SeaCurve sternKeel = new(new(136, 94), new(160, 90), new(188, 56));
        Deck(sketch, sternRail, sternSheer, 140, 187);
        Flank(sketch, sternSheer, sternKeel, 138, 188, jagLeft: true, jagRight: false);
        Castle(sketch, 148, 187, sternSheer);

        SeaBedPieces.Drift(sketch, 66, 102, 34, 8);
        SeaBedPieces.Drift(sketch, 150, 94, 34, 9);
        Plank(sketch, new Vector2(108, 108), new Vector2(132, 112));
        Plank(sketch, new Vector2(30, 98), new Vector2(46, 106));
        Barrel(sketch, 122, 103);
        Anchor(sketch, 180, 100);
        SeaBedPieces.Weed(sketch, 54, 100, 17);
        SeaBedPieces.Weed(sketch, 138, 98, 14);
        SeaBedPieces.Coral(sketch, 82, 112, plum: false);
        SeaBedPieces.Rock(sketch, 16, 94, 8, 5);
        Crust(sketch);
    }

    // The planks of the deck between the far rail and the near edge of the side, with the rail's posts.
    private static void Deck(SeaSketch sketch, in SeaCurve rail, in SeaCurve sheer, int left, int right)
    {
        for (int x = left; x <= right; x++)
        {
            int top = (int)MathF.Round(rail.At(x));
            int bottom = (int)MathF.Round(sheer.At(x));
            for (int y = top; y <= bottom; y++)
            {
                int seam = (y - top) % 5;
                int board = (y - top) / 5;
                SeaInk ink = seam == 0 ? SeaInk.WoodDark : (x + (board * 13)) % 29 == 0 ? SeaInk.WoodDark : board % 2 == 0 ? SeaInk.WoodLit : SeaInk.Wood;
                sketch.Dot(x, y, ink);
            }
        }

        sketch.Seal();
        for (int x = left + 4; x < right - 3; x += 9)
        {
            int top = (int)MathF.Round(rail.At(x));
            if (CellHash.Value(x, 7) > 0.18f)
            {
                sketch.Rect(x, top - 6, 3, 8, SeaInk.Wood);
                sketch.Rect(x, top - 6, 3, 1, SeaInk.WoodPale);
                sketch.Seal();
            }
        }

        for (int x = left + 2; x < right - 2; x++)
        {
            if (x % 41 > 7)
            {
                sketch.Rect(x, (int)MathF.Round(rail.At(x)) - 7, 1, 2, SeaInk.WoodPale);
            }
        }

        sketch.Seal();
    }

    private static void Hatch(SeaSketch sketch, int x, int y, int width, int height)
    {
        sketch.Rect(x - 1, y - 1, width + 2, height + 2, SeaInk.WoodPale);
        sketch.Rect(x + 1, y + 1, width - 2, height - 2, SeaInk.Hollow);
        for (int bar = x + 4; bar < x + width - 2; bar += 4)
        {
            sketch.Rect(bar, y + 1, 1, height - 2, SeaInk.WoodDark);
        }

        sketch.Seal();
    }

    // The side of the hull: strakes following its curves, a gilt wale under the edge, darker toward the keel.
    private static void Flank(SeaSketch sketch, in SeaCurve sheer, in SeaCurve keel, int left, int right, bool jagLeft, bool jagRight)
    {
        ReadOnlySpan<SeaInk> strakes = [SeaInk.WoodPale, SeaInk.WoodLit, SeaInk.Wood, SeaInk.WoodLit, SeaInk.Wood, SeaInk.Wood, SeaInk.WoodDark, SeaInk.WoodDark];
        for (int x = left - 4; x <= right + 4; x++)
        {
            float top = sheer.At(x);
            float bottom = keel.At(x);
            for (int y = (int)MathF.Round(top); y <= (int)MathF.Round(bottom); y++)
            {
                float down = bottom - top < 1f ? 0f : Math.Clamp((y - top) / (bottom - top), 0f, 0.999f);
                int strake = (int)(down * strakes.Length);
                if ((jagLeft && x < left + Splinter(strake, y)) || (jagRight && x > right - Splinter(strake, y)) ||
                    (!jagLeft && x < left) || (!jagRight && x > right))
                {
                    continue;
                }

                float inStrake = (down * strakes.Length) - strake;
                bool seam = inStrake < 1.1f * strakes.Length / MathF.Max(8f, bottom - top);
                bool butt = (x + (strake * 17)) % 37 == 0;
                SeaInk ink = y - (int)MathF.Round(top) < 2 ? SeaInk.WoodPale
                    : strake == 1 && down > 0.15f && down < 0.21f ? SeaInk.Gold
                    : seam || butt ? SeaInk.WoodDeep
                    : strakes[strake];
                sketch.Dot(x, y, ink);
            }
        }

        sketch.Seal();
    }

    private static int Splinter(int strake, int y) => (int)(CellHash.Value(strake, 3) * 12f) + (y % 3);

    // A hole stove in the side, with the frames inside it and broken plank ends around.
    private static void Breach(SeaSketch sketch, int cx, int cy, int rx, int ry)
    {
        for (int y = -ry - 3; y <= ry + 3; y++)
        {
            for (int x = -rx - 3; x <= rx + 3; x++)
            {
                float reach = MathF.Sqrt((x * x / (float)(rx * rx)) + (y * y / (float)(ry * ry)));
                float ragged = 0.82f + (CellHash.Value((x + 40) / 4, (y + 40) / 3) * 0.36f);
                if (reach < ragged)
                {
                    sketch.Dot(cx + x, cy + y, reach > ragged - 0.16f && y < 0 ? SeaInk.Edge : SeaInk.Hollow);
                }
                else if (reach < ragged + 0.14f)
                {
                    sketch.Dot(cx + x, cy + y, y < 0 ? SeaInk.WoodDeep : SeaInk.WoodPale);
                }
            }
        }

        sketch.Seal();
        for (int frame = -10; frame <= 10; frame += 10)
        {
            int half = ry - 2 - (Math.Abs(frame) / 5);
            sketch.Line(SeaInk.WoodDark, new Vector2(cx + frame - 1, cy - half), new Vector2(cx + frame + 2, cy), 3);
            sketch.Line(SeaInk.WoodDark, new Vector2(cx + frame + 2, cy), new Vector2(cx + frame, cy + half), 3);
            sketch.Rect(cx + frame - 2, cy - half, 1, half, SeaInk.Wood);
        }

        sketch.Settle();
    }

    // The raised stern with its windows and lantern.
    private static void Castle(SeaSketch sketch, int left, int right, in SeaCurve sheer)
    {
        float leftFoot = sheer.At(left) + 7f;
        float rightFoot = sheer.At(right) + 5f;
        float leftTop = leftFoot - 30f;
        float rightTop = rightFoot - 30f;
        sketch.Poly(SeaInk.Wood, new(left, leftTop), new(right, rightTop), new(right - 1, rightFoot), new(left + 3, leftFoot));
        sketch.Seal();
        for (int x = left + 1; x < right; x++)
        {
            float t = (x - left) / (float)(right - left);
            int top = (int)MathF.Round(float.Lerp(leftTop, rightTop, t));
            sketch.Rect(x, top + 1, 1, 2, SeaInk.WoodPale);
            sketch.Rect(x, top + 7, 1, 1, SeaInk.Gold);
            sketch.Rect(x, top + 23, 1, 2, SeaInk.WoodDeep);
        }

        sketch.Settle();
        int windows = Math.Max(2, (right - left) / 14);
        for (int i = 0; i < windows; i++)
        {
            int x = left + 7 + (i * ((right - left - 8) / windows));
            int y = (int)MathF.Round(float.Lerp(leftTop, rightTop, (x - left) / (float)(right - left))) + 11;
            sketch.Rect(x - 1, y - 1, 9, 11, SeaInk.Gold);
            sketch.Rect(x, y, 7, 9, SeaInk.Hollow);
            sketch.Rect(x + 3, y, 1, 9, SeaInk.Gold);
            sketch.Rect(x, y + 4, 7, 1, SeaInk.Gold);
            sketch.Seal();
        }

        // The roof of the castle, seen from above, with its rail.
        sketch.Poly(SeaInk.WoodLit, new(left - 2, leftTop + 1), new(left + 6, leftTop - 9), new(right + 2, rightTop - 9), new(right + 2, rightTop + 1));
        sketch.Seal();
        sketch.Line(SeaInk.WoodDark, new Vector2(left + 3, leftTop - 4), new Vector2(right, rightTop - 4));
        sketch.Settle();
        for (int x = left + 8; x < right; x += 8)
        {
            int y = (int)MathF.Round(float.Lerp(leftTop, rightTop, (x - left) / (float)(right - left))) - 9;
            sketch.Rect(x, y - 4, 2, 5, SeaInk.Wood);
            sketch.Seal();
        }

        int lamp = (int)MathF.Round(rightTop) - 14;
        sketch.Rect(right - 3, lamp, 6, 8, SeaInk.Iron);
        sketch.Rect(right - 1, lamp + 2, 2, 4, SeaInk.GoldLit);
        sketch.Rect(right - 2, lamp - 2, 4, 2, SeaInk.IronLit);
        sketch.Seal();
    }

    // A rib of the near side: up out of the keel and curling in.
    private static void Rib(SeaSketch sketch, int x, int foot, int tall, bool broken)
    {
        int height = broken ? tall / 2 : tall;
        Vector2 knee = new(x - 8, foot - (height * 0.5f));
        sketch.Line(SeaInk.Wood, new Vector2(x, foot), knee, 5);
        sketch.Line(SeaInk.Wood, knee, new Vector2(x - 6, foot - height), 4);
        if (!broken)
        {
            sketch.Line(SeaInk.Wood, new Vector2(x - 6, foot - height), new Vector2(x + 1, foot - height - 5), 4);
        }

        sketch.Line(SeaInk.WoodPale, new Vector2(x - 2, foot - 2), knee - new Vector2(1, 0), 1);
        sketch.Line(SeaInk.WoodPale, knee - new Vector2(1, 0), new Vector2(x - 7, foot - height), 1);
        sketch.Seal();
    }

    private static void FarRib(SeaSketch sketch, int x, int foot, int tall, bool broken)
    {
        int height = broken ? tall / 2 : tall;
        Vector2 knee = new(x - 5, foot - (height * 0.6f));
        sketch.Line(SeaInk.WoodDark, new Vector2(x, foot), knee, 4);
        sketch.Line(SeaInk.WoodDark, knee, new Vector2(x, foot - height), 3);
        if (!broken)
        {
            sketch.Line(SeaInk.WoodDark, new Vector2(x, foot - height), new Vector2(x + 7, foot - height - 2), 3);
        }

        sketch.Line(SeaInk.Wood, new Vector2(x - 1, foot - 2), knee - new Vector2(1, 0), 1);
        sketch.Seal();
    }

    private static void Stump(SeaSketch sketch, int x, int foot, int tall)
    {
        sketch.Ellipse(x, foot, 7, 3, SeaInk.WoodDark);
        sketch.Seal();
        Vector2 tip = new(x - (tall * 0.3f), foot - tall);
        sketch.Line(SeaInk.Wood, new Vector2(x, foot), tip, 7);
        sketch.Line(SeaInk.WoodLit, new Vector2(x - 2, foot), tip - new Vector2(2, 0), 2);
        sketch.Line(SeaInk.WoodDark, new Vector2(x + 2, foot), tip + new Vector2(2, 0), 2);

        // Snapped off in long splinters.
        sketch.Poly(SeaInk.WoodPale, tip + new Vector2(-4, 2), tip + new Vector2(-3, -6), tip + new Vector2(-1, -1), tip + new Vector2(2, -8), tip + new Vector2(4, 2));
        sketch.Line(SeaInk.Iron, Vector2.Lerp(new Vector2(x - 3, foot), tip - new Vector2(3, 0), 0.4f), Vector2.Lerp(new Vector2(x + 4, foot), tip + new Vector2(4, 0), 0.4f), 2);
        sketch.Seal();
    }

    // The broken mast on the bed with its yard across it and what is left of the sail.
    private static void FallenMast(SeaSketch sketch, Vector2 from, Vector2 to, bool sail)
    {
        Vector2 along = Vector2.Normalize(to - from);
        Vector2 across = new(-along.Y, along.X);
        Vector2 yard = Vector2.Lerp(from, to, 0.68f);
        Vector2 upper = yard - (across * 24f);
        Vector2 lower = yard + (across * 24f);
        if (sail)
        {
            // Hung from the yard and dragged down onto the sand, torn along its foot.
            Vector2 drop = new(17f, 19f);
            Vector2 foot = lower + drop;
            Vector2 near = upper + drop;
            sketch.Poly(
                SeaInk.Cloth, upper, lower, Vector2.Lerp(lower, foot, 0.9f), Vector2.Lerp(foot, near, 0.18f) - (drop * 0.45f),
                Vector2.Lerp(foot, near, 0.3f), Vector2.Lerp(foot, near, 0.48f) - (drop * 0.25f), Vector2.Lerp(foot, near, 0.66f) + (drop * 0.1f),
                Vector2.Lerp(foot, near, 0.78f) - (drop * 0.5f), Vector2.Lerp(foot, near, 0.86f) - (drop * 0.05f), near - (drop * 0.3f));
            sketch.Seal();
            for (int fold = 1; fold <= 3; fold++)
            {
                Vector2 head = Vector2.Lerp(upper, lower, fold * 0.25f);
                sketch.Line(SeaInk.ClothShade, head + (drop * 0.1f), head + (drop * (fold == 2 ? 0.5f : 0.66f)), 2);
            }

            sketch.Settle();
        }

        sketch.Line(SeaInk.WoodDark, upper, lower, 4);
        sketch.Line(SeaInk.WoodLit, upper - along, lower - along, 1);
        sketch.Seal();
        sketch.Line(SeaInk.Wood, from, to, 7);
        sketch.Line(SeaInk.WoodPale, from - (across * 2f), to - (across * 2f), 1);
        sketch.Line(SeaInk.WoodDark, from + (across * 2f), to + (across * 2f), 2);
        sketch.Line(SeaInk.Iron, Vector2.Lerp(from, to, 0.4f) - (across * 3f), Vector2.Lerp(from, to, 0.4f) + (across * 3f), 3);
        sketch.Seal();
        sketch.Ellipse((int)to.X, (int)to.Y, 5, 4, SeaInk.WoodDark);
        sketch.Ellipse((int)to.X, (int)to.Y - 1, 3, 2, SeaInk.WoodLit);
        sketch.Seal();
    }

    private static void Bowsprit(SeaSketch sketch, Vector2 from, Vector2 to)
    {
        sketch.Line(SeaInk.Wood, from, to, 4);
        sketch.Line(SeaInk.WoodPale, from - new Vector2(0, 1), to - new Vector2(0, 1), 1);
        sketch.Seal();
    }

    private static void Plank(SeaSketch sketch, Vector2 from, Vector2 to)
    {
        sketch.Line(SeaInk.Wood, from, to, 4);
        sketch.Line(SeaInk.WoodLit, from - new Vector2(0, 1), to - new Vector2(0, 1), 1);
        sketch.Seal();
    }

    private static void Barrel(SeaSketch sketch, int x, int y)
    {
        sketch.Ellipse(x, y, 7, 9, SeaInk.Wood);
        sketch.Rect(x - 3, y - 8, 2, 16, SeaInk.WoodLit);
        sketch.Rect(x - 7, y - 4, 15, 2, SeaInk.Iron);
        sketch.Rect(x - 7, y + 3, 15, 2, SeaInk.Iron);
        sketch.Ellipse(x, y - 8, 4, 2, SeaInk.WoodPale);
        sketch.Seal();
    }

    private static void Anchor(SeaSketch sketch, int x, int y)
    {
        sketch.Line(SeaInk.Iron, new Vector2(x, y - 14), new Vector2(x, y + 8), 3);
        sketch.Line(SeaInk.Iron, new Vector2(x - 7, y - 9), new Vector2(x + 7, y - 9), 3);
        sketch.Line(SeaInk.Iron, new Vector2(x, y + 9), new Vector2(x - 8, y + 4), 3);
        sketch.Line(SeaInk.Iron, new Vector2(x, y + 9), new Vector2(x + 8, y + 4), 3);
        sketch.Line(SeaInk.Iron, new Vector2(x - 8, y + 4), new Vector2(x - 8, y), 3);
        sketch.Line(SeaInk.Iron, new Vector2(x + 8, y + 4), new Vector2(x + 8, y), 3);
        sketch.Ellipse(x, y - 16, 3, 3, SeaInk.Iron);
        sketch.Rect(x - 1, y - 14, 1, 20, SeaInk.IronLit);
        sketch.Rect(x, y - 17, 1, 2, SeaInk.Hollow);
        sketch.Seal();
    }

    private static void Crust(SeaSketch sketch)
    {
        sketch.Mottle(SeaInk.WoodDark, SeaInk.Weed, 0.14f, 1, 3);
        sketch.Mottle(SeaInk.Wood, SeaInk.Weed, 0.035f, 2, 3);
        sketch.Mottle(SeaInk.WoodDeep, SeaInk.Barnacle, 0.05f, 3);
    }
}
