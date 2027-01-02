// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.App.Rendering.Common.Mines;

/// <summary>
/// The stone of the ruins of each region of the underworld: two thirds the colour of the region's rock and one third ash
/// grey, so that a ruin stands out from raw rock, with the one thing that grows on it there.
/// </summary>
/// <param name="Crest">The lit top of a wall.</param>
/// <param name="Lit">The lit edge of a block.</param>
/// <param name="Face">A block of the face.</param>
/// <param name="Shade">Its neighbour, and what is turned from the light.</param>
/// <param name="Seam">Between the blocks.</param>
/// <param name="Band">The dark band that runs at one height through every wall.</param>
/// <param name="Outline">The line round a piece.</param>
/// <param name="Grows">What grows on it.</param>
/// <param name="Growth">The colour of it.</param>
/// <param name="GrowthLit">The lit cell of it: on the Sea of Fire an ember crack.</param>
internal sealed record RuinStones(
    ColorRgba Crest, ColorRgba Lit, ColorRgba Face, ColorRgba Shade, ColorRgba Seam, ColorRgba Band, ColorRgba Outline,
    RuinGrowth Grows, ColorRgba Growth, ColorRgba GrowthLit)
{
    private static readonly ColorRgba s_ash = new(0x92, 0x90, 0x94);

    private static readonly RuinStones s_glowcap = Of(
        BiomeKind.GlowcapForest, RuinGrowth.Moss, new ColorRgba(0x3F, 0x7A, 0x46), new ColorRgba(0x7E, 0xB8, 0x5A));

    private static readonly RuinStones s_shore = Of(
        BiomeKind.SunlessShore, RuinGrowth.Silt, new ColorRgba(0x8A, 0x7E, 0x6A), new ColorRgba(0xB6, 0xA8, 0x8C));

    private static readonly RuinStones s_crystal = Of(
        BiomeKind.CrystalForest, RuinGrowth.Crystal, new ColorRgba(0x7C, 0x6C, 0xD0), new ColorRgba(0xD6, 0xC8, 0xFF));

    private static readonly RuinStones s_fire = Of(
        BiomeKind.SeaOfFire, RuinGrowth.Soot, new ColorRgba(0x1C, 0x14, 0x16), new ColorRgba(0xE0, 0x6A, 0x2C));

    /// <summary>Gets the stones of a region; the glowcap forest's for a land that is none of the four.</summary>
    public static RuinStones Of(BiomeKind region) =>
        region == BiomeKind.SunlessShore ? s_shore
        : region == BiomeKind.CrystalForest ? s_crystal
        : region == BiomeKind.SeaOfFire ? s_fire
        : s_glowcap;

    private static RuinStones Of(BiomeKind region, RuinGrowth grows, ColorRgba growth, ColorRgba growthLit)
    {
        WallStyle rock = DeepLooks.Of(region).Wall;
        ColorRgba face = Ashen(rock.Block);
        return new RuinStones(
            Paler(Ashen(rock.Crest), 5), Paler(Ashen(rock.BlockLit), 5), face, Ashen(rock.BlockDeep), Ashen(rock.Seam) with { A = 255 },
            Darker(face), new ColorRgba(0x14, 0x12, 0x1A), grows, growth, growthLit);
    }

    private static ColorRgba Ashen(ColorRgba rock) => new(
        (byte)(((2 * rock.R) + s_ash.R) / 3), (byte)(((2 * rock.G) + s_ash.G) / 3), (byte)(((2 * rock.B) + s_ash.B) / 3), 255);

    // The crest is read in the dark by its tone, never by a light.
    private static ColorRgba Paler(ColorRgba stone, int twelfths) => new(
        (byte)(stone.R + ((255 - stone.R) * twelfths / 12)), (byte)(stone.G + ((255 - stone.G) * twelfths / 12)),
        (byte)(stone.B + ((250 - stone.B) * twelfths / 12)), 255);

    // Toward the blue-violet of every shade.
    private static ColorRgba Darker(ColorRgba face) => new(
        (byte)(face.R * 11 / 20), (byte)(face.G * 11 / 20), (byte)(face.B * 13 / 20), 255);
}
