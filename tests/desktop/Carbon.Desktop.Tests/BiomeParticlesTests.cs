// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Per-biome ambient particles (docs/art/graphics-quality.md): which kinds each biome sheds, and how they sample.</summary>
public sealed class BiomeParticlesTests
{
    private static readonly Vector2 s_min = new(1000f, 2000f);
    private static readonly Vector2 s_max = new(1640f, 2360f);

    private static readonly AmbientParticleKind[] s_movingKinds =
    [
        AmbientParticleKind.Snow,
        AmbientParticleKind.Ash,
        AmbientParticleKind.Embers,
        AmbientParticleKind.Spores,
        AmbientParticleKind.Petals,
        AmbientParticleKind.Sand,
        AmbientParticleKind.Leaves,
        AmbientParticleKind.Pollen,
    ];

    [Fact]
    public void KindsFor_FrozenTundra_IsSnow() =>
        BiomeParticles.KindsFor(BiomeKind.FrozenTundra).ToArray().Should().Equal(AmbientParticleKind.Snow);

    [Fact]
    public void KindsFor_ShedsSnow_ExactlyWhereItSnows()
    {
        foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
        {
            BiomeParticles.KindsFor(biome).Contains(AmbientParticleKind.Snow)
                .Should().Be(Precipitation.IsSnowBiome(biome), $"of {biome}");
        }
    }

    [Fact]
    public void KindsFor_VolcanicAshland_IsAshAndEmbers() =>
        BiomeParticles.KindsFor(BiomeKind.VolcanicAshland).ToArray().Should().Equal(AmbientParticleKind.Ash, AmbientParticleKind.Embers);

    [Fact]
    public void KindsFor_PlainsAndForest_AreALightLayer()
    {
        BiomeParticles.KindsFor(BiomeKind.LushPlains).ToArray().Should().Equal(AmbientParticleKind.Pollen);
        BiomeParticles.KindsFor(BiomeKind.AncientForest).ToArray().Should().Equal(AmbientParticleKind.Leaves);
        BiomeParticles.ShareFor(BiomeKind.LushPlains).Should().BeApproximately(1f / 3f, 1e-5f);
        BiomeParticles.ShareFor(BiomeKind.AncientForest).Should().BeApproximately(1f / 3f, 1e-5f);
        BiomeParticles.ShareFor(BiomeKind.FrozenTundra).Should().Be(1f);
    }

    [Fact]
    public void KindsFor_Beach_IsEmpty() =>
        BiomeParticles.KindsFor(BiomeKind.BeachSand).IsEmpty.Should().BeTrue("the coast sheds nothing");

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
        foreach (AmbientParticleKind kind in s_movingKinds)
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
    public void TrySample_WindChangeAtLargeTime_MovesParticlesOnlyALittle()
    {
        // The wind enters as an integrated phase, so a tiny change of phase moves each particle a tiny amount even late in
        // the session. Distances are measured the short way round the wrapped view, so a particle that wraps is not a jump.
        const float PhaseStep = 0.001f;
        const float MaxNormalisedStep = 0.001f;
        Vector2 span = s_max - s_min;
        foreach (AmbientParticleKind kind in s_movingKinds)
        {
            for (int slot = 0; slot < BiomeParticles.MaxParticlesPerFrame; slot++)
            {
                BiomeParticles.TrySample(kind, slot, 5000f, s_min, s_max, 100f, out Vector2 before, out _, out _);
                BiomeParticles.TrySample(kind, slot, 5000f, s_min, s_max, 100f + PhaseStep, out Vector2 after, out _, out _);

                float dx = (after.X - before.X) / span.X % 1f;
                float dy = (after.Y - before.Y) / span.Y % 1f;
                dx -= MathF.Round(dx);
                dy -= MathF.Round(dy);
                MathF.Abs(dx).Should().BeLessThanOrEqualTo(MaxNormalisedStep, $"{kind} slot {slot} must not teleport when the wind changes");
                MathF.Abs(dy).Should().BeLessThanOrEqualTo(MaxNormalisedStep, $"{kind} slot {slot} must not teleport when the wind changes");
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

    [Theory]
    [InlineData(60)]
    [InlineData(140)]
    public void SplitBudget_AnyBlend_NeverExceedsTheBudget(int budget)
    {
        for (int step = 0; step <= 100; step++)
        {
            float blend = step / 100f;
            (int current, int previous) = BiomeParticleField.SplitBudget(budget, blend, hasPrevious: true);

            (current + previous).Should().Be(budget, $"the two layers share the budget exactly at blend {blend}");
            current.Should().BeInRange(0, budget);
            previous.Should().BeInRange(0, budget);
        }
    }

    [Fact]
    public void SplitBudget_WithoutPrevious_GivesTheWholeBudgetToCurrent() =>
        BiomeParticleField.SplitBudget(140, 1f, hasPrevious: false).Should().Be((140, 0));

    [Fact]
    public void Advance_SamplesFourTimesAPerSecond()
    {
        BiomeParticleField field = new();

        int due = 0;
        for (int step = 0; step < 16; step++)
        {
            due += field.Advance(0.125f, wind: 1f) ? 1 : 0;
        }

        // Two seconds of frames: the first call samples at once, then every quarter second.
        due.Should().Be(8, "the biome is sampled 4 times a second (every 0.25 s) over 2 s");
    }

    [Fact]
    public void Observe_DifferentBiome_CrossFadesOverOneAndAHalfSeconds()
    {
        BiomeParticleField field = new();
        field.Fade.Observe(BiomeKind.FrozenTundra);
        field.Fade.Blend.Should().Be(1f, "the first biome appears at once");

        field.Fade.Observe(BiomeKind.DuneDesert);
        field.Fade.Blend.Should().Be(0f, "a new biome starts its cross-fade from nothing");

        field.Advance(0.75f, wind: 1f);
        field.Fade.Blend.Should().BeApproximately(0.5f, 1e-4f);

        field.Advance(0.75f, wind: 1f);
        field.Fade.Blend.Should().Be(1f, "the cross-fade completes after BiomeCrossFade.Seconds");
    }

    [Fact]
    public void Observe_SameBiome_DoesNotRestartTheCrossFade()
    {
        BiomeParticleField field = new();
        field.Fade.Observe(BiomeKind.FrozenTundra);
        field.Fade.Observe(BiomeKind.DuneDesert);
        field.Advance(0.75f, wind: 1f);

        field.Fade.Observe(BiomeKind.DuneDesert);

        field.Fade.Blend.Should().BeApproximately(0.5f, 1e-4f);
    }

    [Fact]
    public void StreakAxes_SandStreak_IsLongAndThinNotADiamond()
    {
        (Vector2 along, Vector2 across) = BiomeParticleField.StreakAxes(4f);

        across.Length().Should().BeLessThan(along.Length() * 0.25f, "a sand streak is a thin sliver along the wind");
        Vector2.Dot(Vector2.Normalize(along), Vector2.Normalize(across)).Should().BeApproximately(0f, 1e-4f);
    }

    [Fact]
    public void IsParticleHidden_HidesIndoorsAndOverRoofedTiles()
    {
        BiomeParticleField.IsParticleHidden(0f, null, Vector2.Zero, 32f).Should().BeTrue();
        BiomeParticleField.IsParticleHidden(1f, null, new Vector2(16f, 16f), 32f).Should().BeFalse();

        BuildingGrid grid = new(TestStructures.Shipped);
        StructureCatalog catalog = StructureCatalog.LoadEmbedded();
        catalog.TryGet(StructureKind.WoodWall, out StructureDefinition wallDef).Should().BeTrue();
        StructureTile wall = wallDef.CreateTile();

        // Build a closed 5x5 walled room at tiles (10..14, 10..14) so interior tile (12, 12) is roofed.
        for (int i = 10; i <= 14; i++)
        {
            grid.PlaceStructure(i, 10, in wall);
            grid.PlaceStructure(i, 14, in wall);
            grid.PlaceStructure(10, i, in wall);
            grid.PlaceStructure(14, i, in wall);
        }

        BiomeParticleField.IsParticleHidden(1f, grid, new Vector2(12.5f * 32f, 12.5f * 32f), 32f).Should().BeTrue("roofed interior tile hides outdoor biome particles");
        BiomeParticleField.IsParticleHidden(1f, grid, new Vector2(2.5f * 32f, 2.5f * 32f), 32f).Should().BeFalse("unroofed outdoor tile keeps biome particles");
    }
}
