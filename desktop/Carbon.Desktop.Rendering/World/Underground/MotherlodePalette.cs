// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>The colours of one motherlode: its rock, tinted a little by its ore, and the ore itself.</summary>
internal readonly record struct MotherlodePalette(
    ColorRgba Lit, ColorRgba Face, ColorRgba Side, ColorRgba Deep, ColorRgba Break, ColorRgba Outline,
    ColorRgba OreBright, ColorRgba Ore, ColorRgba OreDeep)
{
    private static readonly ColorRgba s_white = new(255, 255, 255);
    private static readonly ColorRgba s_black = new(0, 0, 0);

    /// <summary>Gets the palette of a mass, flashed white by <paramref name="flash"/> when a blow lands.</summary>
    public static MotherlodePalette Of(in MapProp prop, float flash)
    {
        ColorRgba ore = Unpack(prop.ColorSecondary);
        ColorRgba stone = Mix(new ColorRgba(92, 80, 76), ore, 0.07f);
        return new MotherlodePalette(
            Flashed(Mix(stone, s_white, 0.34f), flash),
            Flashed(Mix(stone, s_white, 0.1f), flash),
            Flashed(Mix(stone, s_black, 0.26f), flash),
            Flashed(Mix(stone, s_black, 0.5f), flash),
            Flashed(Mix(Mix(stone, s_white, 0.28f), ore, 0.2f), flash),
            new ColorRgba(16, 12, 14, 235),
            Flashed(Mix(ore, s_white, 0.6f), flash),
            Flashed(ore, flash),
            Flashed(Mix(ore, s_black, 0.42f), flash));
    }

    /// <summary>Gets the colour a packed RGBA prop colour stands for.</summary>
    public static ColorRgba Unpack(uint rgba) => new((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), (byte)rgba);

    private static ColorRgba Flashed(ColorRgba colour, float flash) => flash > 0f ? Mix(colour, s_white, flash * 0.8f) : colour;

    private static ColorRgba Mix(ColorRgba from, ColorRgba to, float share) =>
        new(
            (byte)float.Lerp(from.R, to.R, share),
            (byte)float.Lerp(from.G, to.G, share),
            (byte)float.Lerp(from.B, to.B, share));
}
