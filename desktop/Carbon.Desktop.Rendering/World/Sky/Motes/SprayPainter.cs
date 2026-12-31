// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky.Clouds;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky.Motes;

/// <summary>The cloud of spray a fall ends in: round puffs that swell and drift off with the wind.</summary>
internal static class SprayPainter
{
    private const int Puffs = 10;
    private const float Life = 3.2f;
    private const int Drift = 26;
    private const int Largest = 17;

    /// <summary>Returns how far in art pixels the spray of a fall may stand from its middle.</summary>
    public static int Reach(int width) => (width / 2) + 7 + Drift + Largest;

    public static void Paint(ICellCanvas canvas, in SkyView view, int middle, int foot, int width, in CloudTones cloud)
    {
        ColorRgba lit = ColorRgba.MixAllChannels(new ColorRgba(0xF4, 0xFD, 0xFF), cloud.Lit, 0.45f);
        ColorRgba body = ColorRgba.MixAllChannels(new ColorRgba(0xC4, 0xE8, 0xFA), cloud.Body, 0.45f);
        int puffs = view.Low ? 4 : Puffs + (width / 12);
        for (int i = 0; i < puffs; i++)
        {
            float age = view.Low ? 0.3f : ((view.Time / Life) + CellHash.Value(middle + i, 611)) % 1f;
            int spread = (width / 2) + 7;
            int x = middle + (int)((((i + 0.5f) / puffs) - 0.5f) * 2f * spread) + (int)(age * age * Drift);
            int y = foot + CellHash.Range(middle + i, 612, -5, 7) + (int)(age * 6f);
            int radius = 6 + (int)(age * 6f) + CellHash.Range(middle + i, 613, 0, 3);
            byte alpha = (byte)(245f * Math.Min(1f, Math.Min(age * 5f, (1f - age) * 1.5f)));
            if (view.Low)
            {
                alpha = 190;
            }

            canvas.Ellipse(x, y, radius + 2, radius / 2, body.WithAlpha((byte)(alpha / 2)));
            canvas.Ellipse(x - 1, y - 1, radius, Math.Max(1, (radius / 2) - 1), lit.WithAlpha((byte)(alpha * 7 / 8)));
        }
    }
}
