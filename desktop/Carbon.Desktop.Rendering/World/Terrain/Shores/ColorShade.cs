// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>A ground colour made lighter or darker.</summary>
internal static class ColorShade
{
    public static ColorRgba Of(ColorRgba color, float by) => new(
        (byte)Math.Min(255f, color.R * by), (byte)Math.Min(255f, color.G * by), (byte)Math.Min(255f, color.B * by), color.A);
}
