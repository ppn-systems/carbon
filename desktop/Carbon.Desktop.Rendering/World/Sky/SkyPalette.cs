// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>
/// The colours of one hour of the sky: six bands, how the hour tints what lies below, and the clouds. One set each for
/// day, dawn and dusk, night and rain; the flight and the town under Skyhaven paint with the same ones.
/// </summary>
internal sealed class SkyPalette
{
    private readonly ColorRgba[] _sky;
    private readonly float _tintRed;
    private readonly float _tintGreen;
    private readonly float _tintBlue;

    private SkyPalette(ColorRgba[] sky, ColorRgba backdrop, (float R, float G, float B) tint, ColorRgba cloudLit, ColorRgba cloudBody, ColorRgba cloudUnder)
    {
        _sky = sky;
        this.Backdrop = backdrop;
        (_tintRed, _tintGreen, _tintBlue) = tint;
        this.CloudLit = cloudLit;
        this.CloudBody = cloudBody;
        this.CloudUnder = cloudUnder;
    }

    public static SkyPalette Day { get; } = new(
        [new(0x2C, 0x66, 0xB8), new(0x3C, 0x80, 0xCC), new(0x58, 0x9C, 0xDC), new(0x7C, 0xBA, 0xE8), new(0xA8, 0xD6, 0xEE), new(0xD6, 0xEE, 0xEC)],
        new(0x66, 0xA0, 0xDA),
        (1f, 1f, 1f),
        new(0xFF, 0xFD, 0xF0),
        new(0xE4, 0xF0, 0xFA),
        new(0xA6, 0xB6, 0xE0));

    public static SkyPalette Twilight { get; } = new(
        [new(0x2C, 0x2A, 0x5E), new(0x4C, 0x3C, 0x78), new(0x86, 0x4A, 0x80), new(0xC2, 0x60, 0x70), new(0xEC, 0x88, 0x5A), new(0xFF, 0xC2, 0x74)],
        new(0x96, 0x62, 0x88),
        (1f, 0.80f, 0.78f),
        new(0xFF, 0xD8, 0x9C),
        new(0xE8, 0x98, 0x88),
        new(0x7C, 0x52, 0x82));

    public static SkyPalette Night { get; } = new(
        [new(0x07, 0x0A, 0x1E), new(0x0B, 0x11, 0x2E), new(0x11, 0x1B, 0x40), new(0x19, 0x27, 0x52), new(0x23, 0x35, 0x64), new(0x30, 0x46, 0x74)],
        new(0x34, 0x4A, 0x7E),
        (0.34f, 0.42f, 0.68f),
        new(0x7C, 0x8E, 0xC0),
        new(0x4A, 0x58, 0x8C),
        new(0x28, 0x30, 0x58));

    public static SkyPalette Rain { get; } = new(
        [new(0x35, 0x3F, 0x54), new(0x42, 0x4E, 0x64), new(0x50, 0x5E, 0x74), new(0x60, 0x6F, 0x85), new(0x72, 0x82, 0x96), new(0x86, 0x95, 0xA8)],
        new(0x5C, 0x6A, 0x80),
        (0.66f, 0.72f, 0.82f),
        new(0xC2, 0xCC, 0xDA),
        new(0x93, 0xA0, 0xB4),
        new(0x5C, 0x66, 0x84));

    /// <summary>Gets how many bands of sky there are.</summary>
    public const int Bands = 6;

    /// <summary>Gets the colour of the air below, what one sees looking down past an island.</summary>
    public ColorRgba Backdrop { get; }

    public ColorRgba CloudLit { get; }

    public ColorRgba CloudBody { get; }

    public ColorRgba CloudUnder { get; }

    /// <summary>Returns the set for the hour, the depth of the night and the rain.</summary>
    public static SkyPalette For(float hour, float night, float rain)
    {
        if (rain > 0.35f)
        {
            return Rain;
        }

        if (night > 0.6f)
        {
            return Night;
        }

        bool low = MathF.Abs(hour - 6.2f) < 1.3f || MathF.Abs(hour - 18.5f) < 1.3f;
        return low ? Twilight : Day;
    }

    /// <summary>Returns the colour of a band of sky, 0 at the top.</summary>
    public ColorRgba Sky(int band) => _sky[Math.Clamp(band, 0, Bands - 1)];

    /// <summary>
    /// Returns how a thing of daylight colour <paramref name="color"/> looks at this hour, <paramref name="haze"/> of the way
    /// to the sky above the horizon for what lies far off.
    /// </summary>
    public ColorRgba Lit(ColorRgba color, float haze = 0f)
    {
        ColorRgba far = _sky[Bands - 2];
        float keep = 1f - haze;
        return new ColorRgba(
            (byte)((color.R * _tintRed * keep) + (far.R * haze)),
            (byte)((color.G * _tintGreen * keep) + (far.G * haze)),
            (byte)((color.B * _tintBlue * keep) + (far.B * haze)),
            color.A);
    }
}
