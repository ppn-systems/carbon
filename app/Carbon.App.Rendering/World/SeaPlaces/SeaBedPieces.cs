// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Cells;

namespace Carbon.App.Rendering.World.SeaPlaces;

/// <summary>What lies on the bed around a wreck and a temple alike: weed, coral, stones and what broke off.</summary>
internal static class SeaBedPieces
{
    /// <summary>A tuft of weed rooted at (x, foot).</summary>
    public static void Weed(CellSketch<SeaInk> sketch, int x, int foot, int height)
    {
        for (int blade = -1; blade <= 1; blade++)
        {
            int tall = height - (Math.Abs(blade) * 3);
            for (int i = 0; i < tall; i++)
            {
                int sway = (int)MathF.Round(MathF.Sin((i * 0.6f) + blade + x) * 1.2f);
                sketch.Rect(x + (blade * 3) + sway, foot - i, i < tall - 2 ? 2 : 1, 1, blade == 0 ? SeaInk.WeedLit : SeaInk.Weed);
            }
        }

        sketch.Seal();
    }

    /// <summary>A branching coral.</summary>
    public static void Coral(CellSketch<SeaInk> sketch, int x, int foot, bool plum)
    {
        SeaInk body = plum ? SeaInk.Plum : SeaInk.Coral;
        SeaInk tip = plum ? SeaInk.PlumLit : SeaInk.CoralLit;
        sketch.Line(body, new Vector2(x, foot), new Vector2(x, foot - 9), 3);
        sketch.Line(body, new Vector2(x, foot - 3), new Vector2(x - 6, foot - 8), 2);
        sketch.Line(body, new Vector2(x, foot - 5), new Vector2(x + 6, foot - 11), 2);
        sketch.Line(body, new Vector2(x - 4, foot - 6), new Vector2(x - 4, foot - 10), 2);
        sketch.Rect(x - 1, foot - 11, 2, 2, tip);
        sketch.Rect(x - 7, foot - 10, 2, 2, tip);
        sketch.Rect(x + 5, foot - 13, 2, 2, tip);
        sketch.Rect(x - 5, foot - 12, 2, 2, tip);
        sketch.Seal();
    }

    /// <summary>A rounded rock with a lit crown.</summary>
    public static void Rock(CellSketch<SeaInk> sketch, int x, int y, int rx, int ry)
    {
        sketch.Ellipse(x, y, rx, ry, SeaInk.StoneDeep);
        sketch.Ellipse(x - 1, y - 1, rx - 1, ry - 1, SeaInk.StoneDark);
        sketch.Ellipse(x - 2, y - 2, Math.Max(1, rx / 2), Math.Max(1, ry / 2), SeaInk.Stone);
        sketch.Seal();
    }

    /// <summary>A plank come away from a hull, lying at a slant.</summary>
    public static void Plank(CellSketch<SeaInk> sketch, int x, int y, int length, int slant)
    {
        Vector2 from = new(x - (length / 2), y - (slant / 2));
        Vector2 to = new(x + (length / 2), y + (slant / 2));
        sketch.Line(SeaInk.WoodDark, from, to, 3);
        sketch.Line(SeaInk.Wood, from - Vector2.UnitY, to - Vector2.UnitY);
        sketch.Seal();
    }

    /// <summary>A dressed stone fallen from a wall, tipped a little.</summary>
    public static void Slab(CellSketch<SeaInk> sketch, int x, int y, int wide, int tip)
    {
        int half = wide / 2;
        sketch.Poly(SeaInk.StoneDark, new(x - half, y - 2 + tip), new(x + half, y - 2 - tip), new(x + half, y + 3 - tip), new(x - half, y + 3 + tip));
        sketch.Poly(SeaInk.StoneLit, new(x - half, y - 3 + tip), new(x + half, y - 3 - tip), new(x + half, y - tip), new(x - half, y + tip));
        sketch.Seal();
    }
}
