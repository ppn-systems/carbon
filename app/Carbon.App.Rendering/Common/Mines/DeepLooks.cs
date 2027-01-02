// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;

namespace Carbon.App.Rendering.Common.Mines;

/// <summary>The look of every region of the underworld, a row each: its rock and the light of its air (ADR-227).</summary>
internal static class DeepLooks
{
    private static readonly DeepLook s_glowcap = new(
        new WallStyle(
            false, new(0x5C, 0x9A, 0x94), new(0x3C, 0x6C, 0x6E), new(0x30, 0x54, 0x5A), new(0x27, 0x46, 0x4D),
            new(0x46, 0x78, 0x78), new(0x16, 0x2C, 0x34), new(0x0B, 0x19, 0x1E)),
        new Vector3(0.12f, 0.24f, 0.23f), new Vector3(10f, 44f, 52f), new Vector3(70f, 196f, 176f), 0.42f,
        new(0x86, 0xC4, 0xB8, 0xD0));

    private static readonly DeepLook s_shore = new(
        new WallStyle(
            false, new(0x9A, 0xA6, 0xB0), new(0x6E, 0x78, 0x84), new(0x52, 0x5C, 0x6A), new(0x46, 0x50, 0x5E),
            new(0x72, 0x7E, 0x8C), new(0x2A, 0x32, 0x40), new(0x18, 0x1E, 0x2A)),
        new Vector3(0.14f, 0.19f, 0.28f), new Vector3(7f, 10f, 20f), new Vector3(34f, 44f, 66f), 0.22f,
        new(0xB4, 0xC0, 0xD0, 0xD0));

    private static readonly DeepLook s_crystal = new(
        new WallStyle(
            false, new(0xC0, 0xA8, 0xEC), new(0x8C, 0x76, 0xC0), new(0x66, 0x54, 0x94), new(0x56, 0x46, 0x80),
            new(0x90, 0x7A, 0xC6), new(0x32, 0x28, 0x54), new(0x1E, 0x17, 0x36)),
        new Vector3(0.21f, 0.16f, 0.31f), new Vector3(34f, 38f, 100f), new Vector3(160f, 148f, 236f), 0.55f,
        new(0x70, 0x64, 0x90, 0xD0));

    private static readonly DeepLook s_fire = new(
        new WallStyle(
            false, new(0x86, 0x60, 0x58), new(0x5C, 0x40, 0x3C), new(0x42, 0x2E, 0x2E), new(0x37, 0x26, 0x28),
            new(0x68, 0x46, 0x40), new(0x22, 0x14, 0x16), new(0x12, 0x0A, 0x0C)),
        new Vector3(0.27f, 0.15f, 0.12f), new Vector3(16f, 10f, 10f), new Vector3(16f, 10f, 10f), 0f,
        new(0xC0, 0x90, 0x7C, 0xD0));

    /// <summary>Gets the look of a region; the glowcap forest's for a land that is none of the four.</summary>
    public static DeepLook Of(BiomeKind region) =>
        region == BiomeKind.SunlessShore ? s_shore
        : region == BiomeKind.CrystalForest ? s_crystal
        : region == BiomeKind.SeaOfFire ? s_fire
        : s_glowcap;
}
