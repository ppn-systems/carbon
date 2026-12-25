// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;
using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>
/// About 110 stars in loose clusters, in three sizes, and a faint band of dust across the sky. One star in six is left to
/// <see cref="StarTwinkle"/>. None shines in the calm middle.
/// </summary>
internal sealed class StarSky : IScenePainting
{
    public const int Count = 110;

    private static readonly ColorRgba s_dust = new(150, 164, 214, 20);
    private static readonly ColorRgba s_dustCore = new(176, 188, 232, 34);
    private static readonly ColorRgba s_farStar = new(196, 208, 250, 130);
    private static readonly (float X, float Y)[] s_clusters =
    [
        (0.06f, 0.10f), (0.17f, 0.27f), (0.24f, 0.05f), (0.37f, 0.08f), (0.52f, 0.06f), (0.66f, 0.10f),
        (0.73f, 0.30f), (0.93f, 0.33f), (0.10f, 0.42f), (0.96f, 0.07f),
    ];

    public void Paint(ICellCanvas canvas, SceneLayout layout)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        PaintDust(canvas, layout);
        for (int i = 0; i < Count; i++)
        {
            if (i % 6 == 0 || !TryPlace(layout, i, out int x, out int y))
            {
                continue;
            }

            Draw(canvas, x, y, i, 1f);
        }
    }

    /// <summary>Places star <paramref name="i"/>; returns <see langword="false"/> where the sky shows none.</summary>
    public static bool TryPlace(SceneLayout layout, int i, out int x, out int y)
    {
        if (i % 3 == 2)
        {
            x = (int)(CellHash.Value(i, 1) * layout.Columns);
            y = (int)(CellHash.Value(i, 2) * layout.Rows * 0.48f);
        }
        else
        {
            (float cx, float cy) = s_clusters[(int)(CellHash.Value(i, 3) * s_clusters.Length)];
            float a = CellHash.Value(i, 4) * MathF.Tau;
            float r = CellHash.Value(i, 5);
            x = layout.X(cx) + (int)(MathF.Cos(a) * r * 30f);
            y = layout.Y(cy) + (int)(MathF.Sin(a) * r * 18f);
        }

        int moonX = x - layout.MoonX;
        int moonY = y - layout.MoonY;
        bool behindMoon = (moonX * moonX) + (moonY * moonY) < 26 * 26;
        bool calm = x >= layout.CalmLeft - 1 && x <= layout.CalmRight && y >= layout.CalmTop - 1 && y < layout.CalmBottom;
        return y >= 1 && !behindMoon && !calm;
    }

    /// <summary>Draws star <paramref name="i"/> at a brightness of 0 to 1.</summary>
    public static void Draw(ICellCanvas canvas, int x, int y, int i, float brightness)
    {
        float kind = CellHash.Value(i, 6);
        byte a = (byte)(255f * brightness);
        if (kind > 0.9f)
        {
            canvas.Dot(x, y, new ColorRgba(235, 242, 255, a));
            ColorRgba arm = new(150, 170, 226, (byte)(190f * brightness));
            canvas.Dot(x - 1, y, arm);
            canvas.Dot(x + 1, y, arm);
            canvas.Dot(x, y - 1, arm);
            canvas.Dot(x, y + 1, arm);
        }
        else if (kind > 0.62f)
        {
            canvas.Dot(x, y, i % 4 == 0 ? new ColorRgba(255, 226, 190, a) : new ColorRgba(206, 220, 255, a));
        }
        else
        {
            canvas.Dot(x, y, new ColorRgba(126, 142, 196, (byte)(200f * brightness)));
        }
    }

    // A slanting river of single cells from the lower left up to the right, thickest in its middle line.
    private static void PaintDust(ICellCanvas canvas, SceneLayout layout)
    {
        for (int x = layout.Left; x < layout.Right; x++)
        {
            float t = x / (float)layout.Columns;
            float line = layout.Rows * (0.25f - (0.27f * t) + (0.02f * MathF.Sin(t * 13f)));
            int half = 9 + (int)(5f * MathF.Sin((t * 7f) + 1f));
            for (int dy = -half; dy <= half; dy++)
            {
                int y = (int)line + dy;
                if (y < 0 || layout.IsCalm(x, y))
                {
                    continue;
                }

                // Thick over the upper left and thinning toward the moon.
                float density = (1f - (MathF.Abs(dy) / (half + 1f))) * (0.40f - (0.32f * Math.Clamp(t, 0f, 1f)));
                float pick = CellHash.Value(x, y);
                if (pick < density)
                {
                    // A few of the cells are far stars, so the patch reads as fine and deep rather than as haze.
                    ColorRgba color = pick < density * 0.07f ? s_farStar : CellHash.Value(y, x) > 0.86f ? s_dustCore : s_dust;
                    canvas.Dot(x, y, color);
                }
            }
        }
    }
}
