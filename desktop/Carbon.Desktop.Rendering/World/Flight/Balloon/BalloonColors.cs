// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight.Balloon;

/// <summary>
/// The colours of the balloon: three values a material, shaded by hue (light toward warm yellow, shade toward
/// blue-violet), and one value brighter where the burner lights the envelope from inside.
/// </summary>
internal static class BalloonColors
{
    private static readonly ColorRgba s_outline = new(0x14, 0x18, 0x24);
    private static readonly ColorRgba[] s_cream = [new(0xBE, 0x9C, 0xA4), new(0xF2, 0xE3, 0xBE), new(0xFF, 0xF6, 0xD2), new(0xFF, 0xFB, 0xE4)];
    private static readonly ColorRgba[] s_crimson = [new(0x70, 0x22, 0x4C), new(0xB8, 0x32, 0x3C), new(0xE0, 0x55, 0x3E), new(0xF8, 0x8A, 0x4A)];
    private static readonly ColorRgba[] s_brass = [new(0x93, 0x70, 0x6C), new(0xE0, 0xCA, 0x98), new(0xF8, 0xEA, 0xB0), new(0xFF, 0xF6, 0xC8)];
    private static readonly ColorRgba[] s_net = [new(0x3A, 0x1C, 0x38), new(0x6E, 0x3A, 0x36), new(0x98, 0x62, 0x40), new(0xC0, 0x86, 0x4A)];
    private static readonly ColorRgba[] s_rope = [new(0x6E, 0x55, 0x52), new(0xB4, 0x98, 0x74), new(0xE4, 0xD0, 0x9C), new(0xFF, 0xD8, 0x8A)];
    private static readonly ColorRgba[] s_wicker = [new(0x5A, 0x32, 0x30), new(0x9A, 0x66, 0x36), new(0xCE, 0x9A, 0x52)];
    private static readonly ColorRgba[] s_weave = [new(0x42, 0x24, 0x2C), new(0x6E, 0x43, 0x24), new(0x9A, 0x66, 0x36)];
    private static readonly ColorRgba[] s_sand = [new(0x86, 0x70, 0x70), new(0xC2, 0xA8, 0x7C), new(0xE6, 0xD4, 0xA4)];
    private static readonly ColorRgba[] s_glass = [new(0x7A, 0x5C, 0x40), new(0xC8, 0x96, 0x4C), new(0xE8, 0xC0, 0x70)];
    private static readonly ColorRgba[] s_lamp = [new(0xE8, 0x8A, 0x30), new(0xFF, 0xC4, 0x50), new(0xFF, 0xF0, 0xA8)];

    /// <summary>Returns the colour of a run; <paramref name="glow"/> is how many steps the burner's light raises it.</summary>
    public static ColorRgba Of(BalloonMaterial material, int value, int glow, bool night)
    {
        int shade = Math.Min(3, value + glow);
        return material switch
        {
            BalloonMaterial.Cream => s_cream[shade],
            BalloonMaterial.Crimson => s_crimson[shade],
            BalloonMaterial.Brass => s_brass[shade],
            BalloonMaterial.Net => s_net[shade],
            BalloonMaterial.Rope => s_rope[shade],
            BalloonMaterial.Wicker => s_wicker[value],
            BalloonMaterial.Weave => s_weave[value],
            BalloonMaterial.Sand => s_sand[value],
            BalloonMaterial.Glass => night ? s_lamp[value] : s_glass[value],
            BalloonMaterial.Outline or _ => s_outline,
        };
    }
}
