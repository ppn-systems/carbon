// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Common.LightingAndWeather;

/// <summary>
/// The four colours of every flame. The composite pass knows a flame by them and leaves such a pixel ungraded, so no other
/// art may use exactly these: each is one step off a familiar amber.
/// </summary>
internal static class FlamePalette
{
    private static readonly ColorRgba[] s_colors =
    [
        new(0xC2, 0x42, 0x0D), new(0xFF, 0x9B, 0x3D), new(0xFB, 0xBE, 0x25), new(0xFE, 0xF9, 0xC2),
    ];

    /// <summary>Gets the colours, outermost first.</summary>
    public static ReadOnlySpan<ColorRgba> Colors => s_colors;
}
