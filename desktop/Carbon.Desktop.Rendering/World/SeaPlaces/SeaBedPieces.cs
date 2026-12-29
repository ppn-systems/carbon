// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.SeaPlaces;

/// <summary>What lies on the bed around a wreck and a temple alike: drifted sand, weed, coral and shells.</summary>
internal static class SeaBedPieces
{
    /// <summary>A low heap of sand with a lit crest and a frayed lower edge.</summary>
    public static void Drift(SeaSketch sketch, int cx, int cy, int rx, int ry)
    {
        for (int x = -rx; x <= rx; x++)
        {
            float round = MathF.Sqrt(MathF.Max(0f, 1f - (x * x / (float)(rx * rx))));
            int top = (int)MathF.Round(cy - (ry * round) + ((CellHash.Value((cx + x) / 5, cy) - 0.5f) * 2f));
            int bottom = (int)MathF.Round(cy + (ry * 0.6f * round));
            for (int y = top; y <= bottom; y++)
            {
                SeaInk ink = y <= top + 1 ? SeaInk.SandLit : y >= bottom - 1 ? SeaInk.SandDark : SeaInk.Sand;
                if (y >= bottom - 2 && !CellCanvasShapes.Dither(cx + x, y, 0.5f))
                {
                    continue;
                }

                sketch.Dot(cx + x, y, ink);
            }
        }

        sketch.Settle();
    }

    /// <summary>A tuft of weed rooted at (x, foot).</summary>
    public static void Weed(SeaSketch sketch, int x, int foot, int height)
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
    public static void Coral(SeaSketch sketch, int x, int foot, bool plum)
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
    public static void Rock(SeaSketch sketch, int x, int y, int rx, int ry)
    {
        sketch.Ellipse(x, y, rx, ry, SeaInk.StoneDeep);
        sketch.Ellipse(x - 1, y - 1, rx - 1, ry - 1, SeaInk.StoneDark);
        sketch.Ellipse(x - 2, y - 2, Math.Max(1, rx / 2), Math.Max(1, ry / 2), SeaInk.Stone);
        sketch.Seal();
    }
}
