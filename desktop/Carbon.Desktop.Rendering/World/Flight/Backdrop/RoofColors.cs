// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>The three values of a roof's cloth.</summary>
internal readonly record struct RoofColors(ColorRgba Shade, ColorRgba Mid, ColorRgba Light)
{
    public static RoofColors Tile { get; } = new(new(0x7C, 0x30, 0x44), new(0xBC, 0x50, 0x3C), new(0xE4, 0x7E, 0x4A));

    public static RoofColors Slate { get; } = new(new(0x34, 0x40, 0x6C), new(0x4E, 0x66, 0x92), new(0x7A, 0x98, 0xB8));

    public static RoofColors Thatch { get; } = new(new(0x8A, 0x60, 0x48), new(0xC2, 0x96, 0x4E), new(0xE6, 0xC4, 0x70));
}
