// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Sky.Clouds;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>
/// The colours of the sky at one moment: the palettes the flight paints with, blended by the hour and the weather so
/// that the town's sky turns slowly.
/// </summary>
internal readonly record struct SkyTones(
    ColorRgba Backdrop,
    CloudTones FarCloud,
    CloudTones MidCloud,
    CloudTones NearCloud,
    ColorRgba FarGround,
    ColorRgba FarShade,
    ColorRgba FarShore,
    ColorRgba FarWater)
{
    // What lies far off takes the colour of the air in front of it.
    private const float FarHaze = 0.52f;
    private const float MidHaze = 0.34f;

    /// <summary>Returns how near dawn or dusk the hour is, 0 to 1.</summary>
    public static float WarmthAt(float hour)
    {
        float dawn = 1f - (MathF.Abs(hour - 6.3f) / 1.7f);
        float dusk = 1f - (MathF.Abs(hour - 18.2f) / 1.8f);
        return Math.Clamp(MathF.Max(dawn, dusk), 0f, 1f);
    }

    public static SkyTones At(float hour, float night, float rain)
    {
        float warm = WarmthAt(hour);
        float wet = Math.Clamp(rain * 1.4f, 0f, 1f);
        SkyPalette day = SkyPalette.Day;
        SkyPalette low = SkyPalette.Twilight;
        SkyPalette dark = SkyPalette.Night;
        SkyPalette grey = SkyPalette.Rain;

        ColorRgba Blend(ColorRgba d, ColorRgba l, ColorRgba n, ColorRgba r) =>
            ColorRgba.MixAllChannels(ColorRgba.MixAllChannels(ColorRgba.MixAllChannels(d, l, warm), n, night), r, wet * (1f - (night * 0.7f)));

        ColorRgba air = Blend(day.Backdrop, low.Backdrop, dark.Backdrop, grey.Backdrop);
        CloudTones near = new(
            Blend(day.CloudLit, low.CloudLit, dark.CloudLit, grey.CloudLit),
            Blend(day.CloudBody, low.CloudBody, dark.CloudBody, grey.CloudBody),
            Blend(day.CloudUnder, low.CloudUnder, dark.CloudUnder, grey.CloudUnder));

        // The land far below keeps two muted values; at night it is little more than a darker patch.
        float showing = 0.34f - (0.18f * night);
        ColorRgba green = new(0x4E, 0x82, 0x54);
        ColorRgba sand = new(0xE0, 0xCC, 0x94);
        ColorRgba water = new(0xB4, 0xE4, 0xF4);
        return new SkyTones(
            air,
            Hazed(near, air, FarHaze),
            Hazed(near, air, MidHaze),
            Hazed(near, air, 0.06f),
            ColorRgba.MixAllChannels(air, green, showing),
            ColorRgba.MixAllChannels(air, green, showing * 1.5f),
            ColorRgba.MixAllChannels(air, sand, showing),
            ColorRgba.MixAllChannels(air, water, showing));
    }

    private static CloudTones Hazed(in CloudTones cloud, ColorRgba air, float haze) =>
        new(
            ColorRgba.MixAllChannels(cloud.Lit, air, haze),
            ColorRgba.MixAllChannels(cloud.Body, air, haze),
            ColorRgba.MixAllChannels(cloud.Under, air, haze));
}
