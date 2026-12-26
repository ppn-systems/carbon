// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>The tone of anything wet: toward a blue-violet about a quarter darker. The terrain shader takes it from here too.</summary>
internal static class WetTone
{
    public const byte Red = 0xBC;
    public const byte Green = 0xC6;
    public const byte Blue = 0xDB;

    /// <summary>Gets <paramref name="color"/> as it looks at <paramref name="wet"/> (0..1); dry is the colour itself.</summary>
    public static ColorRgba Of(ColorRgba color, float wet) => wet <= 0f
        ? color
        : new ColorRgba(Toward(color.R, Red, wet), Toward(color.G, Green, wet), Toward(color.B, Blue, wet), color.A);

    private static byte Toward(byte channel, byte tone, float wet) =>
        (byte)((channel * (1f - (wet * (1f - (tone / 255f))))) + 0.5f);
}
