// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>The table of shores: which biome has which, and what each looks like (docs/art/look.md, shores).</summary>
internal static class ShoreStyles
{
    private static readonly ColorRgba s_shelf = ShoreShelf.Rgba;

    private static readonly ShoreStyle s_sand = new(
        Land:
        [
            new(3, 10, 0x11u, Rgb(0xC2AB80), Beyond: 1),
            new(2, 4, 0x12u, Rgb(0xA89070)),
        ],
        Water:
        [
            new(4, 10, 0x13u, s_shelf, Cover: 0.45f, Beyond: 6),
            new(4, 10, 0x13u, Rgb(0x9FD6CC), Cover: 0.85f),
        ],
        ShoreDecor.None,
        ShoreFoam.Surf);

    private static readonly ShoreStyle s_grass = new(
        Land: [],
        Water:
        [
            new(5, 9, 0x21u, s_shelf, Cover: 0.42f, Beyond: 4),
            new(5, 5, 0x22u, Rgb(0x2F6E78), Facing: ShoreFacing.Front),
            new(4, 4, 0x22u, Rgb(0x3E3140), Facing: ShoreFacing.Front),
            new(3, 3, 0x22u, Rgb(0x6B5138), Facing: ShoreFacing.Front),
        ],
        ShoreDecor.Turf,
        ShoreFoam.Thin);

    private static readonly ShoreStyle s_swamp = new(
        Land: [new(3, 9, 0x31u, Rgb(0x4A4230))],
        Water: [new(3, 7, 0x32u, Rgb(0x4A4A30), Cover: 0.4f)],
        ShoreDecor.Puddles | ShoreDecor.Scum | ShoreDecor.Reeds,
        ShoreFoam.None);

    private static readonly ShoreStyle s_snow = new(
        Land:
        [
            new(3, 3, 0x43u, Rgb(0xA9C3DA), Facing: ShoreFacing.Lit),
            new(2, 2, 0x43u, Rgb(0xEEF3F8)),
        ],
        Water:
        [
            new(4, 9, 0x41u, s_shelf, Cover: 0.4f, Beyond: 4),
            new(2, 5, 0x42u, Rgb(0xBFD9EA), Cover: 0.95f),
            new(1, 1, 0x43u, Rgb(0xA9C3DA), Facing: ShoreFacing.Shaded),
        ],
        ShoreDecor.Ice,
        ShoreFoam.None);

    private static readonly ShoreStyle s_rock = new(
        Land: [],
        Water:
        [
            new(5, 9, 0x51u, s_shelf, Cover: 0.35f, Beyond: 3),
            new(2, 2, 0x52u, Rgb(0x26303E), Cover: 0.62f),
        ],
        ShoreDecor.Stones,
        ShoreFoam.Stones);

    private static readonly ShoreStyle s_volcanic = new(
        Land:
        [
            new(3, 8, 0x61u, Rgb(0x2A2630)),
            new(1, 1, 0x63u, Rgb(0x4A4250)),
        ],
        Water: [new(4, 10, 0x62u, Rgb(0x14202C), Cover: 0.5f)],
        ShoreDecor.Basalt,
        ShoreFoam.Grey);

    /// <summary>Gets the shore of a land biome, or <c>null</c> where there is none (water and the sky abyss).</summary>
    public static ShoreStyle? Of(BiomeKind biome) => biome switch
    {
        BiomeKind.BeachSand or BiomeKind.DuneDesert => s_sand,
        BiomeKind.LushPlains or BiomeKind.Savanna or BiomeKind.BlossomWoods or BiomeKind.AncientForest or
            BiomeKind.TropicalJungle => s_grass,
        BiomeKind.MistySwamp => s_swamp,
        BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks => s_snow,
        BiomeKind.RedMesa or BiomeKind.Cavern => s_rock,
        BiomeKind.VolcanicAshland => s_volcanic,
        BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.SkyAbyss or _ => null,
    };

    private static ColorRgba Rgb(uint hex) => new((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
}
