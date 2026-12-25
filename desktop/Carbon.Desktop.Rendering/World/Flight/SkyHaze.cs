// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>What lies far off takes the colour of the sky behind it, in opaque cells.</summary>
internal static class SkyHaze
{
    /// <summary>Returns <paramref name="color"/> gone <paramref name="share"/> of the way to the sky at row <paramref name="row"/>.</summary>
    public static ColorRgba At(in FlightView view, ColorRgba color, int row, float share)
    {
        ColorRgba sky = view.Palette.Sky(SkyBands.At(0, Math.Clamp(row, 0, view.Rows - 1), view.Rows));
        return new ColorRgba(
            (byte)(color.R + ((sky.R - color.R) * share)),
            (byte)(color.G + ((sky.G - color.G) * share)),
            (byte)(color.B + ((sky.B - color.B) * share)));
    }
}
