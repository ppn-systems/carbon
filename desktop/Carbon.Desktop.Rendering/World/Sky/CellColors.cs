// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>Mixing of the sky's colours.</summary>
internal static class CellColors
{
    public static ColorRgba Mix(ColorRgba from, ColorRgba to, float share)
    {
        float t = Math.Clamp(share, 0f, 1f);
        return new ColorRgba(
            (byte)(from.R + ((to.R - from.R) * t)),
            (byte)(from.G + ((to.G - from.G) * t)),
            (byte)(from.B + ((to.B - from.B) * t)),
            (byte)(from.A + ((to.A - from.A) * t)));
    }

    public static ColorRgba Tint(ColorRgba color, float red, float green, float blue) => new(
        (byte)Math.Min(255f, color.R * red), (byte)Math.Min(255f, color.G * green), (byte)Math.Min(255f, color.B * blue), color.A);
}
