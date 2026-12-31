// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Rendering.Atmospherics.Biomes;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Desktop.Rendering.Atmospherics.Weather;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Per-biome ambient particles (docs/art/look.md): what each biome sheds, where each particle is and how it is drawn.</summary>
public sealed class BiomeParticlesTests
{
    private static readonly RectangleF s_view = new(1000f, 2000f, 656f, 369f);

    private static readonly AmbientParticleKind[] s_motes =
    [
        AmbientParticleKind.Snow,
        AmbientParticleKind.Ash,
        AmbientParticleKind.Embers,
        AmbientParticleKind.Spores,
        AmbientParticleKind.Petals,
        AmbientParticleKind.Leaves,
        AmbientParticleKind.Pollen,
    ];

    [Theory]
    [InlineData(BiomeKind.FrozenTundra, AmbientParticleKind.Snow, 180)]
    [InlineData(BiomeKind.AlpinePeaks, AmbientParticleKind.Snow, 180)]
    [InlineData(BiomeKind.MistySwamp, AmbientParticleKind.Spores, 40)]
    [InlineData(BiomeKind.TropicalJungle, AmbientParticleKind.Spores, 40)]
    [InlineData(BiomeKind.BlossomWoods, AmbientParticleKind.Petals, 28)]
    [InlineData(BiomeKind.DuneDesert, AmbientParticleKind.Sand, 24)]
    [InlineData(BiomeKind.LushPlains, AmbientParticleKind.Pollen, 16)]
    [InlineData(BiomeKind.AncientForest, AmbientParticleKind.Leaves, 14)]
    public void ShedBy_EachLand_HoldsItsKindAndCount(BiomeKind biome, AmbientParticleKind kind, int perScreen) =>
        BiomeParticles.ShedBy(biome).ToArray().Should().Equal(new ParticleShed(kind, perScreen));

    [Fact]
    public void ShedBy_VolcanicAshland_IsAshAndEmbers() =>
        BiomeParticles.ShedBy(BiomeKind.VolcanicAshland).ToArray().Should()
            .Equal(new ParticleShed(AmbientParticleKind.Ash, 60), new ParticleShed(AmbientParticleKind.Embers, 24));

    [Fact]
    public void ShedBy_Beach_IsEmpty() => BiomeParticles.ShedBy(BiomeKind.BeachSand).IsEmpty.Should().BeTrue("the coast sheds nothing");

    [Fact]
    public void ShedBy_ShedsSnow_ExactlyWhereItSnows()
    {
        foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
        {
            bool snows = BiomeParticles.ShedBy(biome).ToArray().Any(s => s.Kind == AmbientParticleKind.Snow);
            snows.Should().Be(SnowLand.Is(biome), $"of {biome}");
        }
    }

    [Fact]
    public void CountFor_LowShowsAThird_AndReducedMotionHalf()
    {
        BiomeParticles.CountFor(90, GraphicsQuality.High, reduceMotion: false).Should().Be(90f);
        BiomeParticles.CountFor(90, GraphicsQuality.Low, reduceMotion: false).Should().Be(30f);
        BiomeParticles.CountFor(90, GraphicsQuality.High, reduceMotion: true).Should().Be(45f);
    }

    [Fact]
    public void SlotsPerSquare_AZoomedOutView_HoldsNoMoreThanTheRestingOne()
    {
        float resting = BiomeParticles.SlotsPerSquare(90f, 656f * 369f);
        float out4 = BiomeParticles.SlotsPerSquare(90f, 4f * 656f * 369f);

        (out4 * 4f).Should().BeApproximately(resting, 1e-3f);
        BiomeParticles.SlotsPerSquare(90f, 100f).Should().Be(resting);
    }

    [Fact]
    public void A_flake_keeps_its_path_when_the_camera_moves()
    {
        RectangleF moved = new(s_view.X + 70f, s_view.Y + 40f, s_view.Width, s_view.Height);
        RectangleF shared = new(moved.X + 4f, moved.Y + 4f, s_view.Width - 82f, s_view.Height - 52f);

        foreach (float time in new[] { 3f, 4.25f, 61f })
        {
            Vector2[] before = Snow(s_view, time, shared);
            Vector2[] after = Snow(moved, time, shared);

            before.Should().NotBeEmpty();
            after.Should().BeEquivalentTo(before, "the camera shows the same flakes where they are");
        }
    }

    [Fact]
    public void A_flake_falls_a_path_of_its_own_square()
    {
        Particle now = BiomeParticles.Sample(AmbientParticleKind.Snow, 3, -2, 0, 10f, new WindField(10f, 0f), false, false);
        Particle next = BiomeParticles.Sample(AmbientParticleKind.Snow, 3, -2, 0, 10.1f, new WindField(10.1f, 0f), false, false);

        next.Position.Y.Should().BeGreaterThan(now.Position.Y, "a flake falls");
        Vector2.Distance(now.Position, next.Position).Should().BeLessThan(5f);
    }

    [Fact]
    public void Sample_AChangeOfRain_DoesNotTeleportAParticle()
    {
        foreach (AmbientParticleKind kind in s_motes)
        {
            for (int slot = 0; slot < 40; slot++)
            {
                Particle before = BiomeParticles.Sample(kind, 4, 7, slot, 5000f, new WindField(5000f, 0.5f), false, false);
                Particle after = BiomeParticles.Sample(kind, 4, 7, slot, 5000f, new WindField(5000f, 0.501f), false, false);

                Vector2.Distance(before.Position, after.Position).Should().BeLessThan(0.5f, $"{kind} {slot}");
            }
        }
    }

    [Fact]
    public void Sample_AnyTime_StaysWithinReachOfItsSquare()
    {
        foreach (AmbientParticleKind kind in s_motes)
        {
            for (float time = 0f; time < 2000f; time += 53.7f)
            {
                Vector2 at = BiomeParticles.Sample(kind, 2, 3, 1, time, new WindField(time, 1f), false, false).Position;
                Vector2 square = new(2 * BiomeParticles.GridSize, 3 * BiomeParticles.GridSize);
                Vector2 nearest = Vector2.Clamp(at, square, square + new Vector2(BiomeParticles.GridSize));
                Vector2.Distance(at, nearest).Should().BeLessThan(BiomeParticles.Overhang, $"{kind} at {time}");
            }
        }
    }

    [Fact]
    public void Sample_EmbersWithReducedFlashes_HoldTheirLight()
    {
        HashSet<(byte, byte, byte)> colours = [];
        for (float time = 0f; time < 20f; time += 0.05f)
        {
            ColorRgba c = BiomeParticles.Sample(AmbientParticleKind.Embers, 1, 1, 0, time, new WindField(time, 0f), false, reduceFlashes: true).Color;
            _ = colours.Add((c.R, c.G, c.B));
        }

        colours.Should().HaveCount(1);
    }

    [Fact]
    public void No_mote_is_larger_than_three_art_pixels()
    {
        int dots = 0;
        const int Draws = 10000;
        for (int i = 0; i < Draws; i++)
        {
            MoteShape shape = MoteShapes.Of(i / (float)Draws);
            MoteShapes.Cells(shape).Should().BeInRange(1, MoteShapes.MaxCells);
            dots += shape == MoteShape.Dot ? 1 : 0;
        }

        (dots / (float)Draws).Should().BeApproximately(0.4f, 0.001f);
    }

    [Fact]
    public void Sand_IsRunsOfThreeToNineCellsInOneRowBrokenOnce()
    {
        for (int band = 0; band < 50; band++)
        {
            for (int row = 0; row < SandStreaks.RowsPerBand; row++)
            {
                SandStreak streak = SandStreaks.Sample(2, 5, band, row, 9f, false, 1.5f);

                (streak.Lead + streak.Tail).Should().BeInRange(3, 9);
                streak.Lead.Should().BeGreaterThan(0);
                streak.Gap.Should().BeInRange(1, 2);
            }
        }
    }

    [Fact]
    public void Draw_HoldsAThousandVerticesAtMost()
    {
        using GeometryCapture capture = new();
        foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
        {
            BiomeParticleField field = new();
            field.Fade.Observe(biome);

            IReadOnlyList<Carbon.Graphics.Batching.Vertices.VertexColor> drawn =
                capture.Draw(batch => field.Draw(batch, Scene(s_view, 12f), []));

            drawn.Count.Should().BeLessThanOrEqualTo(1000, $"of {biome}");
        }
    }

    [Fact]
    public void Draw_TwoLandsOfTheSameMotes_DrawThemOnce()
    {
        using GeometryCapture capture = new();
        BiomeParticleField one = new();
        one.Fade.Observe(BiomeKind.MistySwamp);
        BiomeParticleField both = new();
        both.Fade.Observe(BiomeKind.MistySwamp);
        both.Fade.Observe(BiomeKind.TropicalJungle);
        both.Advance(0.75f);

        IReadOnlyList<Carbon.Graphics.Batching.Vertices.VertexColor> alone =
            capture.Draw(batch => one.Draw(batch, Scene(s_view, 12f), []));
        IReadOnlyList<Carbon.Graphics.Batching.Vertices.VertexColor> fading =
            capture.Draw(batch => both.Draw(batch, Scene(s_view, 12f), []));

        fading.Select(v => (v.Position, v.Color)).Should().Equal(alone.Select(v => (v.Position, v.Color)));
    }

    [Theory]
    [InlineData((int)BiomeKind.MistySwamp)]
    [InlineData((int)BiomeKind.VolcanicAshland)]
    public void Draw_TheGlowingMotes_LightTheWholeViewNotItsTop(int biome)
    {
        using GeometryCapture capture = new();
        BiomeParticleField field = new();
        field.Fade.Observe((BiomeKind)biome);
        List<PointLight> lights = [];
        ParticleScene night = new(0f, s_view, GraphicsQuality.High, 1f, 0f, 1f, false, false, Wind: default, LeafWind: default);
        float lowest = 0f;
        for (int second = 0; second < 20; second++)
        {
            lights.Clear();
            _ = capture.Draw(batch => field.Draw(batch, night with { Time = second }, lights));
            lights.Count.Should().BeLessThanOrEqualTo(BiomeParticleField.MaxLights);
            lowest = Math.Max(lowest, lights.Select(l => l.Position.Y).DefaultIfEmpty(0f).Max());
        }

        lowest.Should().BeGreaterThan(s_view.Y + (s_view.Height * 0.75f));
    }

    [Fact]
    public void Particles_allocate_nothing_in_a_frame()
    {
        using GeometryCapture capture = new();
        BiomeParticleField snow = new();
        snow.Fade.Observe(BiomeKind.FrozenTundra);
        BiomeParticleField sand = new();
        sand.Fade.Observe(BiomeKind.DuneDesert);
        List<PointLight> lights = new(32);
        capture.Batch.Begin();

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 600, i =>
        {
            capture.Batch.End();
            capture.Batch.Begin();
            lights.Clear();
            snow.Draw(capture.Batch, Scene(s_view, i * 0.016f), lights);
            sand.Draw(capture.Batch, Scene(s_view, i * 0.016f), lights);
        });

        capture.Batch.End();
        window.Bytes.Should().Be(0, $"the air is drawn every frame ({window})");
    }

    [Fact]
    public void Advance_SamplesFourTimesAPerSecond()
    {
        BiomeParticleField field = new();

        int due = 0;
        for (int step = 0; step < 16; step++)
        {
            due += field.Advance(0.125f) ? 1 : 0;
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

        field.Advance(0.75f);
        field.Fade.Blend.Should().BeApproximately(0.5f, 1e-4f);

        field.Advance(0.75f);
        field.Fade.Blend.Should().Be(1f, "the cross-fade completes after BiomeCrossFade.Seconds");
    }

    [Fact]
    public void Observe_SameBiome_DoesNotRestartTheCrossFade()
    {
        BiomeParticleField field = new();
        field.Fade.Observe(BiomeKind.FrozenTundra);
        field.Fade.Observe(BiomeKind.DuneDesert);
        field.Advance(0.75f);

        field.Fade.Observe(BiomeKind.DuneDesert);

        field.Fade.Blend.Should().BeApproximately(0.5f, 1e-4f);
    }

    [Fact]
    public void IsParticleHidden_HidesIndoorsAndOverRoofedTiles()
    {
        BiomeParticleField.IsParticleHidden(0f, null, Vector2.Zero, 32f).Should().BeTrue();
        BiomeParticleField.IsParticleHidden(1f, null, new Vector2(16f, 16f), 32f).Should().BeFalse();

        BuildingGrid grid = new(TestStructures.Shipped, PieceListeners.None);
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

    private static ParticleScene Scene(RectangleF view, float time) =>
        new(time, view, GraphicsQuality.High, 0f, 0f, 1f, false, false, Wind: default, LeafWind: default);

    // The first corner of every quad of snow drawn for a view, kept where it lies in the part both views share.
    private static Vector2[] Snow(RectangleF view, float time, RectangleF shared)
    {
        using GeometryCapture capture = new();
        BiomeParticleField field = new();
        field.Fade.Observe(BiomeKind.FrozenTundra);
        return
        [
            .. capture.Draw(batch => field.Draw(batch, Scene(view, time), []))
                .Select(v => v.Position)
                .Where(p => p.X >= shared.X && p.X <= shared.X + shared.Width && p.Y >= shared.Y && p.Y <= shared.Y + shared.Height),
        ];
    }
}
