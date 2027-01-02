// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>
/// The colours of <see cref="RuinInk"/> in one region: about two thirds its rock and one third ash grey, so that a ruin
/// stands out from raw rock, and the one growth of the region.
/// </summary>
internal sealed class RuinPalette
{
    private static readonly ColorRgba s_ash = new(0x9A, 0x95, 0x98);

    private static readonly RuinPalette s_glowcap = new(
        new(0x5C, 0x9A, 0x94), new(0x3C, 0x6C, 0x6E), new(0x27, 0x46, 0x4D), new(0x16, 0x2C, 0x34), new(0x4C, 0x7A, 0x3E), new(0x8C, 0xB4, 0x52));

    private static readonly RuinPalette s_shore = new(
        new(0x9A, 0xA6, 0xB0), new(0x6E, 0x78, 0x84), new(0x46, 0x50, 0x5E), new(0x2A, 0x32, 0x40), new(0x84, 0x7C, 0x68), new(0xB4, 0xA8, 0x86));

    private static readonly RuinPalette s_crystal = new(
        new(0xC0, 0xA8, 0xEC), new(0x8C, 0x76, 0xC0), new(0x56, 0x46, 0x80), new(0x32, 0x28, 0x54), new(0x6C, 0xB8, 0xD4), new(0xD4, 0xF4, 0xFF));

    private static readonly RuinPalette s_fire = new(
        new(0x86, 0x60, 0x58), new(0x5C, 0x40, 0x3C), new(0x37, 0x26, 0x28), new(0x22, 0x14, 0x16), new(0x24, 0x18, 0x1A), new(0xA8, 0x36, 0x1C));

    private readonly ColorRgba[] _colours;

    private RuinPalette(ColorRgba crest, ColorRgba block, ColorRgba deep, ColorRgba seam, ColorRgba growth, ColorRgba growthLit)
    {
        _colours =
        [
            default,
            new(0x12, 0x10, 0x1C),
            new(0x0C, 0x09, 0x14),
            Warm(Mix(crest, s_ash, 0.34f), 46),
            Warm(Mix(crest, s_ash, 0.34f), 10),
            Mix(block, s_ash, 0.34f),
            Cool(Mix(deep, s_ash, 0.22f)),
            Cool(Mix(seam, s_ash, 0.12f)),
            growth,
            growthLit,
            new(0x22, 0x1A, 0x22),
            new(0x6E, 0x68, 0x70),
            new(0xA8, 0xA0, 0xA0),
            new(0x6A, 0x1C, 0x1C),
            new(0xC0, 0x3A, 0x22),
            new(0xFF, 0x7A, 0x3A),
            new(0x3A, 0x22, 0x28),
            new(0x6E, 0x46, 0x30),
            new(0xA8, 0x74, 0x46),
            new(0x52, 0x44, 0x4A),
            new(0x8C, 0x7A, 0x62),
            new(0xC4, 0xB0, 0x86),
            new(0xB4, 0x9C, 0x6C),
            new(0x22, 0x22, 0x30),
            new(0x46, 0x48, 0x58),
            new(0x8A, 0x90, 0xA2),
            new(0xA8, 0x74, 0x58),
            new(0x6C, 0x46, 0x42),
        ];
    }

    public static RuinPalette Of(BiomeKind region) =>
        region == BiomeKind.SunlessShore ? s_shore
        : region == BiomeKind.CrystalForest ? s_crystal
        : region == BiomeKind.SeaOfFire ? s_fire
        : s_glowcap;

    public ColorRgba this[RuinInk ink] => _colours[(int)ink];

    private static ColorRgba Mix(ColorRgba from, ColorRgba to, float share) => new(
        (byte)float.Lerp(from.R, to.R, share), (byte)float.Lerp(from.G, to.G, share), (byte)float.Lerp(from.B, to.B, share));

    // Light turns to warm yellow and shade to blue violet.
    private static ColorRgba Warm(ColorRgba colour, int more) => new(
        (byte)Math.Min(255, colour.R + more + 10), (byte)Math.Min(255, colour.G + more + 4), (byte)Math.Min(255, colour.B + (more / 2)));

    private static ColorRgba Cool(ColorRgba colour) => new(
        (byte)Math.Max(0, colour.R - 2), (byte)Math.Max(0, colour.G - 6), (byte)Math.Min(255, colour.B + 12));
}
