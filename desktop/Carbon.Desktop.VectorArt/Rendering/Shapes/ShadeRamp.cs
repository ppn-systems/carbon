// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Rendering.Shapes;

/// <summary>
/// Derives the light and dark cel-shading bands for a fill colour by hue: light turns toward warm yellow, shade toward
/// blue-violet. Greys have no hue to turn, so they mix with a cool shade and a warm light. Near-black and near-white
/// colours use half strength so outlines and eyes stay crisp.
/// </summary>
internal static class ShadeRamp
{
    private const float WarmHue = 50f;
    private const float WarmTurn = 12f;
    private const float LightSaturation = 0.9f;
    private const float LightValueLift = 0.14f;
    private const float CoolHue = 250f;
    private const float CoolTurn = 16f;
    private const float DarkSaturation = 1.12f;
    private const float DarkValue = 0.76f;

    // Skin keeps nearly its own hue in the shade: turned as far as cloth it goes mauve and reads as stubble.
    private const float SkinCoolTurn = 6f;
    private const float SkinDarkValue = 0.86f;
    private const float GreySaturation = 0.10f;
    private const float GreyDarkMix = 0.18f;
    private const float GreyLightMix = 0.10f;
    private const float NearBlackLuminance = 0.08f;
    private const float NearWhiteLuminance = 0.92f;

    private static readonly ColorRgba s_greyShade = new(0x2B, 0x2F, 0x5A, 255);
    private static readonly ColorRgba s_greyLight = new(0xFF, 0xF1, 0xD0, 255);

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

        (float hue, float saturation, float value) = ToHsv(baseColor);
        if (saturation < GreySaturation)
        {
            return (MixRounded(baseColor, s_greyLight, GreyLightMix * effective), MixRounded(baseColor, s_greyShade, GreyDarkMix * effective));
        }

        ColorRgba top = FromHsv(
            Turn(hue, WarmHue, WarmTurn * effective),
            saturation * (1f - ((1f - LightSaturation) * effective)),
            value + (LightValueLift * effective * (1f - value)),
            baseColor.A);
        ColorRgba bottom = FromHsv(
            Turn(hue, CoolHue, CoolTurn * effective),
            saturation * (1f + ((DarkSaturation - 1f) * effective)),
            value * (1f - ((1f - DarkValue) * effective)),
            baseColor.A);
        return (top, bottom);
    }

    /// <summary>Returns the bands of a skin colour: the usual light, and a shade that stays warm and close to it.</summary>
    /// <param name="skin">Skin colour used for the middle band.</param>
    /// <param name="strength">Shading strength; zero returns the skin colour for both bands.</param>
    public static (ColorRgba Top, ColorRgba Bottom) ForSkin(ColorRgba skin, float strength = 1f)
    {
        if (strength <= 0f)
        {
            return (skin, skin);
        }

        (float hue, float saturation, float value) = ToHsv(skin);
        ColorRgba bottom = FromHsv(
            Turn(hue, CoolHue, SkinCoolTurn * strength),
            saturation,
            value * (1f - ((1f - SkinDarkValue) * strength)),
            skin.A);
        return (For(skin, strength).Top, bottom);
    }

    // Moves a hue toward a target by at most step degrees, the short way round the wheel.
    private static float Turn(float hue, float target, float step)
    {
        float delta = Wrap(target - hue + 540f, 360f) - 180f;
        return Wrap(hue + Math.Clamp(delta, -step, step) + 360f, 360f);
    }

    // What is left of a few turns, as the remainder gives it to the bit: taking a turn off never rounds. The remainder is a
    // call into the C library, and a crown asks for eleven of them a shape.
    private static float Wrap(float angle, float turn)
    {
        while (angle >= turn)
        {
            angle -= turn;
        }

        return angle;
    }

    private static float Luminance(ColorRgba c) =>
        ((0.2126f * c.R) + (0.7152f * c.G) + (0.0722f * c.B)) / 255f;

    private static (float Hue, float Saturation, float Value) ToHsv(ColorRgba c)
    {
        float r = c.R / 255f;
        float g = c.G / 255f;
        float b = c.B / 255f;
        float max = MathF.Max(r, MathF.Max(g, b));
        float delta = max - MathF.Min(r, MathF.Min(g, b));
        if (delta <= 0f)
        {
            return (0f, 0f, max);
        }

        float sector = max == r ? (g - b) / delta : (max == g ? ((b - r) / delta) + 2f : ((r - g) / delta) + 4f);
        return (Wrap((sector * 60f) + 360f, 360f), delta / max, max);
    }

    private static ColorRgba FromHsv(float hue, float saturation, float value, byte alpha)
    {
        float s = Math.Clamp(saturation, 0f, 1f);
        float v = Math.Clamp(value, 0f, 1f);
        return new ColorRgba(Channel(5f), Channel(3f), Channel(1f), alpha);

        byte Channel(float n)
        {
            float k = Wrap(n + (hue / 60f), 6f);
            return (byte)MathF.Round(255f * (v - (v * s * Math.Clamp(MathF.Min(k, 4f - k), 0f, 1f))));
        }
    }

    private static ColorRgba MixRounded(ColorRgba a, ColorRgba b, float t) => new(
        (byte)MathF.Round(a.R + ((b.R - a.R) * t)),
        (byte)MathF.Round(a.G + ((b.G - a.G) * t)),
        (byte)MathF.Round(a.B + ((b.B - a.B) * t)),
        a.A);
}
