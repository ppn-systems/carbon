// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>
/// Derives the light and dark cel-shading bands for a fill colour. Lighten and darken amounts scale with strength;
/// near-black and near-white colours use half strength so outlines and eyes stay crisp.
/// </summary>
internal static class ShadeRamp
{
    private const float LightenAmount = 0.14f;
    private const float DarkenAmount = 0.20f;
    private const float NearBlackLuminance = 0.08f;
    private const float NearWhiteLuminance = 0.92f;

    /// <summary>Returns the top (light) and bottom (dark) band colours for <paramref name="baseColor"/>. Alpha is preserved.</summary>
    /// <param name="baseColor">Fill colour used for the middle band.</param>
    /// <param name="strength">Shading strength; zero returns the base colour for both bands.</param>
    public static (ColorRgba Top, ColorRgba Bottom) For(ColorRgba baseColor, float strength = 1f)
    {
        if (strength <= 0f)
        {
            return (baseColor, baseColor);
        }

        float effective = strength;
        float luminance = Luminance(baseColor);
        if (luminance < NearBlackLuminance || luminance > NearWhiteLuminance)
        {
            effective *= 0.5f;
        }

        ColorRgba top = Lighten(baseColor, LightenAmount * effective);
        ColorRgba bottom = Darken(baseColor, DarkenAmount * effective);
        return (top, bottom);
    }

    private static float Luminance(ColorRgba c) =>
        ((0.2126f * c.R) + (0.7152f * c.G) + (0.0722f * c.B)) / 255f;

    private static ColorRgba Lighten(ColorRgba c, float amount) =>
        new(
            Lift(c.R, amount),
            Lift(c.G, amount),
            Lift(c.B, amount),
            c.A);

    private static ColorRgba Darken(ColorRgba c, float amount) =>
        new(
            Drop(c.R, amount),
            Drop(c.G, amount),
            Drop(c.B, amount),
            c.A);

    private static byte Lift(byte channel, float amount) =>
        (byte)MathF.Round(channel + ((255f - channel) * amount));

    private static byte Drop(byte channel, float amount) =>
        (byte)MathF.Round(channel * (1f - amount));
}
