// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky.Motes;

/// <summary>On a clear day a pale bow of cells stands in the spray.</summary>
internal static class MistBowPainter
{
    private const byte Pale = 100;
    private const int Band = 2;

    private static readonly ColorRgba[] s_bands =
        [new(0xFF, 0x8C, 0x9C), new(0xFF, 0xBE, 0x78), new(0xFF, 0xEC, 0x90), new(0xA4, 0xF0, 0xA8), new(0x8C, 0xC8, 0xFF), new(0xC0, 0xA0, 0xFF)];

    public static float ShowingAt(float hour, float night, float rain) =>
        night > 0.15f || rain > 0.2f || hour is < 7f or > 18f ? 0f : 1f - (night / 0.15f);

    /// <summary>Returns how far in art pixels the bow of a fall may stand from its middle.</summary>
    public static int Reach(int width) => Radius(width) + (Radius(width) / 3);

    public static void Paint(ICellCanvas canvas, in SkyView view, int middle, int foot, int width)
    {
        float showing = view.Low ? 0f : ShowingAt(view.Hour, view.Night, view.Rain);
        if (showing <= 0f)
        {
            return;
        }

        int radius = Radius(width);
        int cx = middle + (radius / 3);
        int cy = foot + 8;
        for (int band = 0; band < s_bands.Length; band++)
        {
            int outer = radius - (band * Band);
            for (int dx = -outer; dx <= outer; dx++)
            {
                // The arc fades into the spray at both ends.
                float rise = MathF.Sqrt((outer * outer) - (dx * dx));
                float share = Math.Clamp(((rise / outer) - 0.25f) / 0.5f, 0f, 1f);
                if (share > 0f)
                {
                    canvas.Fill(cx + dx, cy - (int)MathF.Round(rise), 1, Band, s_bands[band].WithAlpha((byte)(Pale * share * showing)));
                }
            }
        }
    }

    private static int Radius(int width) => (width / 2) + 20;
}
