// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>The rock of a floating island, the same seen from the balloon and from its rim.</summary>
internal static class RockColors
{
    public static ColorRgba Outline { get; } = new(0x1C, 0x1A, 0x32);

    public static ColorRgba Light { get; } = new(0xB4, 0x94, 0x86);

    public static ColorRgba Mid { get; } = new(0x82, 0x68, 0x78);

    public static ColorRgba Shade { get; } = new(0x50, 0x3E, 0x62);
}
