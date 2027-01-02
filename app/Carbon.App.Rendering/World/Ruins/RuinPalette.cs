// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.Common.Mines;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>
/// The colours of <see cref="RuinInk"/> in one region: the stones the walls are laid in (<see cref="RuinStones"/>), and
/// what is the same everywhere.
/// </summary>
internal sealed class RuinPalette
{
    private static readonly RuinPalette s_glowcap = new(RuinStones.Of(BiomeKind.GlowcapForest));
    private static readonly RuinPalette s_shore = new(RuinStones.Of(BiomeKind.SunlessShore));
    private static readonly RuinPalette s_crystal = new(RuinStones.Of(BiomeKind.CrystalForest));
    private static readonly RuinPalette s_fire = new(RuinStones.Of(BiomeKind.SeaOfFire));

    private readonly ColorRgba[] _colours;

    private RuinPalette(RuinStones stones) =>
        _colours =
        [
            default,
            stones.Outline,
            new(0x0C, 0x09, 0x14),
            stones.Crest,
            stones.Lit,
            stones.Face,
            stones.Shade,
            stones.Band,
            stones.Growth,
            stones.GrowthLit,
            new(0x22, 0x1A, 0x22),
            new(0x4A, 0x42, 0x4E),
            new(0x6E, 0x68, 0x70),
            new(0x9C, 0x94, 0x96),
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

    public static RuinPalette Of(BiomeKind region) =>
        region == BiomeKind.SunlessShore ? s_shore
        : region == BiomeKind.CrystalForest ? s_crystal
        : region == BiomeKind.SeaOfFire ? s_fire
        : s_glowcap;

    public ColorRgba this[RuinInk ink] => _colours[(int)ink];
}
