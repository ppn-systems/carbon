// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Common.Mines;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.App.Rendering.Atmospherics.Biomes;

/// <summary>
/// What hangs in the air of the lands of the underworld: spores under the caps, winking motes among the crystals and mist on
/// the shore; water drips from every roof but the burning one, which sheds the ash of the surface's fire lands.
/// </summary>
internal static class DeepParticles
{
    private static readonly ParticleShed[] s_caps = [new(AmbientParticleKind.Spores, 56), new(AmbientParticleKind.CaveDrip, 5)];
    private static readonly ParticleShed[] s_crystal = [new(AmbientParticleKind.Glimmer, 30), new(AmbientParticleKind.CaveDrip, 4)];
    private static readonly ParticleShed[] s_shore = [new(AmbientParticleKind.Mist, 34), new(AmbientParticleKind.CaveDrip, 10)];
    private static readonly ColorRgba s_glimmer = new(0xE0, 0xD4, 0xFF, 230);

    /// <summary>The colour of a mote of mist.</summary>
    public static readonly ColorRgba Mist = new(0x8C, 0xA0, 0xC0, 70);

    /// <summary>Gets the sheds of a land; <paramref name="ash"/> for the Sea of Fire, none for any other biome.</summary>
    public static ParticleShed[] ShedBy(BiomeKind region, ParticleShed[] ash, ParticleShed[] none) =>
        region == BiomeKind.SeaOfFire ? ash
        : region == BiomeKind.GlowcapForest ? s_caps
        : region == BiomeKind.CrystalForest ? s_crystal
        : region == BiomeKind.SunlessShore ? s_shore
        : none;

    /// <summary>Gets the colour of a glimmer as it winks.</summary>
    public static ColorRgba Glimmer(float time, float phase) =>
        s_glimmer with { A = (byte)(s_glimmer.A * (0.55f + (0.45f * MathF.Sin((time * 1.7f) + phase)))) };
}
