// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>Shading of the sky's colours.</summary>
internal static class CellColors
{
    public static ColorRgba Tint(ColorRgba color, float red, float green, float blue) => new(
        (byte)Math.Min(255f, color.R * red), (byte)Math.Min(255f, color.G * green), (byte)Math.Min(255f, color.B * blue), color.A);
}
