// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Maps.Biomes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Per-biome ambient particles (docs/art/graphics-quality.md): which kinds each biome sheds, and how they sample.</summary>
public sealed class BiomeParticlesTests
{
    private static readonly Vector2 s_min = new(1000f, 2000f);
    private static readonly Vector2 s_max = new(1640f, 2360f);

    [Fact]
    public void KindsFor_FrozenTundra_IsSnow() =>
        BiomeParticles.KindsFor(BiomeType.FrozenTundra).ToArray().Should().Equal(AmbientParticleKind.Snow);

    [Fact]
    public void KindsFor_VolcanicAshland_IsAshAndEmbers() =>
        BiomeParticles.KindsFor(BiomeType.VolcanicAshland).ToArray().Should().Equal(AmbientParticleKind.Ash, AmbientParticleKind.Embers);

    [Fact]
    public void KindsFor_LushPlains_IsEmpty() =>
        BiomeParticles.KindsFor(BiomeType.LushPlains).IsEmpty.Should().BeTrue("plains shed nothing");

    [Fact]
    public void TrySample_SameInputs_IsDeterministic()
    {
        for (int slot = 0; slot < 20; slot++)
        {
            bool first = BiomeParticles.TrySample(AmbientParticleKind.Snow, slot, 12.5f, s_min, s_max, 1f, out Vector2 p1, out float s1, out _);
            bool second = BiomeParticles.TrySample(AmbientParticleKind.Snow, slot, 12.5f, s_min, s_max, 1f, out Vector2 p2, out float s2, out _);

            first.Should().BeTrue();
            second.Should().Be(first);
            p2.Should().Be(p1);
            s2.Should().Be(s1);
        }
    }

    [Fact]
    public void TrySample_PositionStaysInsideView()
    {
        // Wrapping keeps every kind inside the view, even long after the animation clock has run far ahead.
        AmbientParticleKind[] kinds = [AmbientParticleKind.Snow, AmbientParticleKind.Ash, AmbientParticleKind.Embers, AmbientParticleKind.Spores, AmbientParticleKind.Petals, AmbientParticleKind.Sand];
        foreach (AmbientParticleKind kind in kinds)
        {
            for (int slot = 0; slot < BiomeParticles.MaxParticlesPerFrame; slot += 7)
            {
                for (float time = 0f; time < 5000f; time += 137.3f)
                {
                    BiomeParticles.TrySample(kind, slot, time, s_min, s_max, 2f, out Vector2 p, out _, out _).Should().BeTrue();
                    p.X.Should().BeInRange(s_min.X, s_max.X);
                    p.Y.Should().BeInRange(s_min.Y, s_max.Y);
                }
            }
        }
    }

    [Fact]
    public void TrySample_NoneKind_DrawsNothing() =>
        BiomeParticles.TrySample(AmbientParticleKind.None, 0, 1f, s_min, s_max, 1f, out _, out _, out _).Should().BeFalse();

    [Fact]
    public void BudgetFor_EveryPreset_StaysWithinTheParticleCap()
    {
        BiomeParticles.BudgetFor(GraphicsQuality.Low).Should().Be(0);
        BiomeParticles.BudgetFor(GraphicsQuality.Medium).Should().Be(60);
        BiomeParticles.BudgetFor(GraphicsQuality.High).Should().Be(140);
        BiomeParticles.MaxParticlesPerFrame.Should().Be(140);
    }
}
