// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Atmospherics.Biomes;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Desktop.Rendering.Atmospherics.Weather;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering.Props;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Trees that differ, nights with shape and small animals (prompt 149): every number the look depends on, the limits on
/// quads and lights, and no allocation per frame.
/// </summary>
public sealed class LivingWildsTests : IDisposable
{
    private const float ViewWidth = 820f;
    private const float ViewHeight = 462f;

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly GeometryBatch _batch;

    public LivingWildsTests() => _batch = new GeometryBatch(_device) { MinLineThickness = 1.5f };

    public void Dispose()
    {
        _batch.Dispose();
        _device.Dispose();
    }

    [Fact]
    public void Canopy_SizeAndTint_AreOneOfThreeAndWithinRange()
    {
        HashSet<float> sizes = [];
        for (int i = 0; i < 400; i++)
        {
            MapProp tree = Tree(new Vector2(i * 32f, i * 7f));
            sizes.Add(PropStance.CanopyScaleOf(in tree));
            PropStance.CanopyTintOf(in tree).Should().BeInRange(0.90f, 1.08f);
            MapProp again = tree;
            PropStance.CanopyScaleOf(in again).Should().Be(PropStance.CanopyScaleOf(in tree), "the hash is of the position");
            CanopyShade.Radius(in tree).Should().BeApproximately(tree.CanopyRadius * PropStance.CanopyScaleOf(in tree) * 1.1f, 1e-3f);
        }

        sizes.Should().BeEquivalentTo([0.86f, 1f, 1.14f]);
    }

    [Fact]
    public void CanopyShade_LitterAndFerns_FollowTheirShares()
    {
        int[] counts = [.. Enumerable.Range(0, 1000).Select(i => CanopyShade.LeafCount((uint)i * 2654435761u))];
        counts.Should().OnlyContain(c => c >= 3 && c <= 6);
        counts.Distinct().Should().HaveCount(4);
        Enumerable.Range(0, 4000).Count(i => CanopyShade.HasFerns((uint)i * 2654435761u)).Should().BeInRange(1050, 1350, "three trees in ten");
    }

    [Fact]
    public void The_shade_of_a_crown_has_no_equal_points()
    {
        Span<ShadeStrip> strips = stackalloc ShadeStrip[16];
        for (uint seed = 1; seed < 200; seed++)
        {
            CrownShadeShape.Write(seed * 2654435761u, 40, 1f, strips);

            ShadeStrip[] edge = strips.ToArray();
            edge.Should().NotBeEquivalentTo(edge.Select(s => new ShadeStrip(s.Right, s.Left)).ToArray(), o => o.WithStrictOrdering(), "west and east differ");
            int[] west = [.. edge.Select(s => s.Left)];
            Enumerable.Range(1, west.Length - 2)
                .All(i => (west[i] - west[i - 1]) * (west[i + 1] - west[i]) < 0)
                .Should().BeFalse($"an edge that goes in and out point by point is a star (seed {seed})");
        }
    }

    [Theory]
    [InlineData(MapPropKind.WillowTree, 3, 3)]
    [InlineData(MapPropKind.SnowPine, 3, 3)]
    [InlineData(MapPropKind.PineTree, 3, 2)]
    [InlineData(MapPropKind.OakTree, 2, 3)]
    [InlineData(MapPropKind.BirchTree, 2, 2)]
    [InlineData(MapPropKind.DeadTree, 0, 3)]
    [InlineData(MapPropKind.PalmTree, 1, 3)]
    [InlineData(MapPropKind.Boulder, 0, 3)]
    public void PropArt_CrownsAndPalettes_AreAsMany(MapPropKind type, int crowns, int palettes)
    {
        VectorArtLibrary.LoadOrDefault()!.TryGetProp((byte)type, out CompiledPropArt? art).Should().BeTrue();

        art!.CanopyCrowns.Should().HaveCount(crowns);
        art.GroundBodies[0].Should().HaveCount(palettes);
        if (crowns > 1)
        {
            Enumerable.Range(0, 200).Select(i => art.SelectCrownIndex((uint)i * 2654435761u)).Distinct().Should().HaveCount(crowns);
        }
    }

    [Fact]
    public void Fireflies_WithReducedFlashes_HoldTheSameOnesLit_WhateverTheirOrder()
    {
        int lit = 0;
        for (uint i = 0; i < 400; i++)
        {
            uint seed = i * 2654435761u;
            float first = FireflyField.Shown(seed, 0f, steady: true);
            lit += first >= 0f ? 1 : 0;
            for (int frame = 1; frame < 100; frame++)
            {
                FireflyField.Shown(seed, frame * 0.1f, steady: true).Should().Be(first);
            }
        }

        lit.Should().BeInRange(70, 130, "one in four");

        // The same flies stay lit when another group comes nearer and the list is sorted again.
        FireflyField field = new();
        field.Begin(Vector2.Zero);
        field.Offer(new Vector2(10f, 0f), 3u);
        field.Offer(new Vector2(600f, 0f), 4u);
        List<PointLight> before = [];
        field.CollectLights(before, 5f, 1f, 0f, steady: true);
        field.Begin(new Vector2(600f, 0f));
        field.Offer(new Vector2(10f, 0f), 3u);
        field.Offer(new Vector2(600f, 0f), 4u);
        List<PointLight> after = [];
        field.CollectLights(after, 5f, 1f, 0f, steady: true);
        after.Select(l => l.Position).Should().BeEquivalentTo(before.Select(l => l.Position));
    }

    [Fact]
    public void Places_HeldLastFrame_StayWhenNearerOnesAreOffered()
    {
        WildSpots spots = new(2);
        spots.Begin(Vector2.Zero);
        spots.Offer(new Vector2(100f, 0f), 1u);
        spots.Offer(new Vector2(200f, 0f), 2u);

        spots.Begin(Vector2.Zero);
        spots.Offer(new Vector2(10f, 0f), 3u);
        spots.Offer(new Vector2(100f, 0f), 1u);
        spots.Offer(new Vector2(200f, 0f), 2u);
        spots.Spots.ToArray().Select(s => s.Seed).Should().Equal(1u, 2u);

        spots.Begin(Vector2.Zero);
        spots.Offer(new Vector2(10f, 0f), 3u);
        spots.Offer(new Vector2(100f, 0f), 1u);
        spots.Spots.ToArray().Select(s => s.Seed).Should().Equal(1u, 3u);
    }

    [Fact]
    public void MoonPools_ThatReachTheViewFromOutside_AreAlreadyThere()
    {
        MoonPools pools = new();
        List<PointLight> wide = [];
        ChunkWorld2D ground = FlatGround.Plain(80);
        pools.Collect(wide, 0f, new Vector2(-2000f), new Vector2(2000f), 0.3f, ground);
        PointLight pool = wide[0];

        // A view that stops short of the pool's place, but not of its light.
        Vector2 min = pool.Position + new Vector2(pool.Radius * 0.6f, -10f);
        MoonPools near = new();
        List<PointLight> lights = [];
        near.Collect(lights, 0f, min, min + new Vector2(20f), 0.3f, ground);
        lights.Should().Contain(l => l.Radius == pool.Radius);
    }

    [Fact]
    public void Firefly_Flashes_ForThreeTenthsThenDarkFromNineTenthsToTwoSeconds()
    {
        for (uint seed = 1; seed < 40; seed++)
        {
            const float Step = 0.001f;
            List<float> lit = [];
            List<float> dark = [];
            float run = 0f;
            bool was = FireflyField.Flash(seed, 0f) >= 0f;
            for (int i = 1; i < 20000; i++)
            {
                run += Step;
                bool now = FireflyField.Flash(seed, i * Step) >= 0f;
                if (now != was)
                {
                    (was ? lit : dark).Add(run);
                    run = 0f;
                    was = now;
                }
            }

            lit.Skip(1).Should().OnlyContain(s => MathF.Abs(s - 0.3f) < 0.01f);
            dark.Skip(1).Should().OnlyContain(s => s >= 0.89f && s <= 2.01f);
        }

        FireflyField.Fade(night: 0.3f, rain: 0f).Should().Be(0f, "not by day");
        FireflyField.Fade(night: 1f, rain: 0.6f).Should().Be(0f, "not in heavy rain");
        FireflyField.Fade(night: 1f, rain: 0f).Should().Be(1f);
    }

    [Fact]
    public void Fireflies_GatherOnlyAboutOfferedPlaces_WithSmallLights()
    {
        FireflyField field = new();
        List<PointLight> lights = [];
        field.Begin(Vector2.Zero);
        field.CollectLights(lights, 1f, 1f, 0f, steady: false);
        lights.Should().BeEmpty("no bush or water, no fireflies");

        for (uint i = 0; i < 20; i++)
        {
            field.Offer(new Vector2(i * 300f, 0f), i);
        }

        field.GroupCount.Should().Be(6);
        int most = 0;
        for (float t = 0f; t < 20f; t += 0.05f)
        {
            lights.Clear();
            field.CollectLights(lights, t, 1f, 0f, steady: false);
            most = Math.Max(most, lights.Count);
            lights.Should().OnlyContain(l => l.Radius == 20f);
        }

        most.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(FireflyField.MaxFlies);
    }

    [Fact]
    public void MoonPools_AreNoneAtNewMoonOrInRain_AndNeverMoreThanTen()
    {
        MoonPools.Intensity(moonLight: 0f, rain: 0f).Should().Be(0f);
        MoonPools.Intensity(moonLight: 1f, rain: 1f).Should().Be(0f);
        MoonPools.Intensity(moonLight: 1f, rain: 0f).Should().Be(0.3f);

        MoonPools pools = new();
        List<PointLight> lights = [];
        ChunkWorld2D ground = FlatGround.Plain(140);
        pools.Collect(lights, 0f, Vector2.Zero, new Vector2(4000f, 4000f), 0f, ground);
        lights.Should().BeEmpty();

        pools.Collect(lights, 0f, Vector2.Zero, new Vector2(4000f, 4000f), 0.4f, ground);
        lights.Should().HaveCount(MoonPools.Max);
        lights.Should().OnlyContain(l => l.Radius >= 90f && l.Radius <= 150f);
        List<PointLight> later = [];
        pools.Collect(later, 3.5f, Vector2.Zero, new Vector2(4000f, 4000f), 0.4f, ground);
        for (int i = 0; i < lights.Count; i++)
        {
            Vector2.Distance(lights[i].Position, later[i].Position).Should().BeInRange(1f, 48f, "a pool drifts about its place");
        }
    }

    [Fact]
    public void Startle_FliesFromTheNearPlayer_AndComesBackWhenTheyLeave()
    {
        StartleMemory startle = new();
        Vector2 home = new(100f, 0f);
        startle.Offset(1u, home, new Vector2(20f, 0f), 0f, 40f, 24f, 0.5f).Should().Be(Vector2.Zero, "80 units is not close");

        Vector2 near = new(70f, 0f);
        _ = startle.Offset(1u, home, near, 1f, 40f, 24f, 0.5f);
        startle.Offset(1u, home, near, 1.5f, 40f, 24f, 0.5f).Should().Be(new Vector2(24f, 0f), "24 units away within half a second");

        Vector2 gone = new(-400f, 0f);
        _ = startle.Offset(1u, home, gone, 2f, 40f, 24f, 0.5f);
        startle.Offset(1u, home, gone, 3.3f, 40f, 24f, 0.5f).Should().Be(Vector2.Zero);
    }

    [Fact]
    public void Animals_KeepToTheirGroundAndRhythm()
    {
        Enum.GetValues<BiomeKind>().Where(ButterflyLife.LivesIn).Order().Should()
            .Equal(BiomeKind.LushPlains, BiomeKind.TropicalJungle, BiomeKind.BlossomWoods);

        for (int cycle = 0; cycle < 500; cycle++)
        {
            (FishLife.JumpStart(cycle + 1) - FishLife.JumpStart(cycle)).Should().BeInRange(4f, 9f);
        }

        FishLife.TryGetJump(FishLife.JumpStart(3) + 0.2f, out int jumping, out float progress).Should().BeTrue();
        jumping.Should().Be(3);
        progress.Should().BeApproximately(0.2f / FishLife.JumpSeconds, 1e-3f);
        FishLife.TryGetJump(FishLife.JumpStart(3) + 0.5f, out _, out _).Should().BeFalse("a jump lasts 450 ms");
        for (uint seed = 0; seed < 100; seed++)
        {
            (2f * FishLife.LoopRadius(seed * 2654435761u)).Should().BeInRange(30f, 60f);
        }
    }

    [Fact]
    public void NightEyes_AreOnePairFarFromThePlayer_ThatBlink()
    {
        NightEyes eyes = new();
        eyes.Begin(1f);
        eyes.Offer(new Vector2(40f, 0f), 1u, Vector2.Zero);
        eyes.TryGetPosition(1f, out _).Should().BeFalse("a bush in the player's own light holds no eyes");

        eyes.Offer(new Vector2(400f, 0f), 2u, Vector2.Zero);
        eyes.Offer(new Vector2(0f, 400f), 3u, Vector2.Zero);
        eyes.Settle();
        List<PointLight> lights = [];
        eyes.CollectLights(lights, 1f);
        lights.Should().ContainSingle();
        Vector2 held = lights[0].Position;

        eyes.Begin(2f);
        eyes.Offer(new Vector2(400f, 0f), 2u, Vector2.Zero);
        eyes.Offer(new Vector2(0f, 400f), 3u, Vector2.Zero);
        eyes.Offer(new Vector2(-400f, 0f), 4u, Vector2.Zero);
        eyes.Settle();
        lights.Clear();
        eyes.CollectLights(lights, 2f);
        lights.Should().ContainSingle().Which.Position.Should().Be(held, "a window keeps its bush");

        eyes.Begin(3f);
        eyes.Offer(new Vector2(-400f, 0f), 4u, Vector2.Zero);
        eyes.Settle();
        lights.Clear();
        eyes.CollectLights(lights, 3f);
        lights.Should().BeEmpty("the bush has gone, so the eyes stay away until the next window");

        NightEyes.Open(2.7f).Should().BeFalse("they blink");
        NightEyes.Open(8f).Should().BeFalse("and they leave");
    }

    [Fact]
    public void GlowPlants_AreOneInTwelve_AndSteadyWithReducedFlashes()
    {
        Enumerable.Range(0, 1200).Count(i => GlowPlants.Glows((uint)i)).Should().Be(100);
        GlowPlants.Intensity(3u, 0f, steady: true).Should().Be(0.35f).And.Be(GlowPlants.Intensity(3u, 1.2f, steady: true));
        GlowPlants.Intensity(3u, 0f, steady: false).Should().NotBe(GlowPlants.Intensity(3u, 0.6f, steady: false), "it breathes");
    }

    // The ground of the captures: swamp, forest, tundra, shallows and plains of world 1337.
    [Theory]
    [InlineData(294, -498)]
    [InlineData(-48, -6)]
    [InlineData(-264, -210)]
    [InlineData(-90, 84)]
    [InlineData(-24, 24)]
    public void Wilds_OnRealGround_KeepTheirLimits(int tileX, int tileY)
    {
        (ChunkWorld2D world, Vector2 centre) = Ground(tileX, tileY);
        Wilds wilds = new();
        List<PointLight> lights = new(64);
        WildsFrame frame = Frame(centre, rich: true);
        _batch.Begin();
        wilds.DrawGround(_batch, world, world.TileSize, lights, in frame, MoonPools.Intensity(1f, 0f), steadyLights: false, still: false);
        int ground = this.Quads();
        SkyFrame noon = Above(frame, night: 0f);
        wilds.DrawAbove(_batch, in noon);
        int day = this.Quads();
        SkyFrame midnight = Above(frame, night: 1f);
        wilds.DrawAbove(_batch, in midnight);
        int night = this.Quads() - day + ground;
        _batch.End();

        // Issue #649: the shade under a crown is three steps (prompt 280 D7), and the swamp has 32 crowns in one view, so
        // the limit of 600 set for a pass without steps is 900. All of them go out in one batch.
        day.Should().BeLessThan(900, "everything from the start of the frame stays under 900 quads by day");
        night.Should().BeLessThan(900, "and by night");
        lights.Should().HaveCountLessThanOrEqualTo(MoonPools.Max + GlowPlants.Max, "at most 20 more lights");
    }

    [Fact]
    public void Wilds_OnLow_HoldOnlyTheShadeUnderCrowns()
    {
        (ChunkWorld2D world, Vector2 centre) = Ground(-90, 84);
        Wilds wilds = new();
        List<PointLight> lights = [];
        WildsFrame frame = Frame(centre, rich: false);
        _batch.Begin();

        wilds.DrawGround(_batch, world, world.TileSize, lights, in frame, 0.4f, steadyLights: false, still: false);
        SkyFrame noon = Above(frame, night: 0f);
        wilds.DrawAbove(_batch, in noon);

        // D10: Low keeps the shade and nothing else of the wilds.
        int low = this.Quads();
        lights.Should().BeEmpty();
        _batch.End();

        _batch.Begin();
        foreach (Carbon.Maps.Data.Chunk2D chunk in world.Chunks.Active)
        {
            foreach (MapProp prop in chunk.Props)
            {
                if (prop.HasCanopy && CanopyShade.Touches(in prop, frame.Min, frame.Max))
                {
                    CanopyShade.Draw(_batch, in prop, rich: false);
                }
            }
        }

        low.Should().BePositive().And.Be(this.Quads());
        _batch.End();
    }

    [Fact]
    public void Wilds_SteadyFrames_AllocateNothing()
    {
        (ChunkWorld2D world, Vector2 centre) = Ground(-90, 84);
        Wilds wilds = new();
        List<PointLight> lights = new(128);
        float time = 0f;

        void Draw()
        {
            time += 1f / 60f;
            lights.Clear();
            WildsFrame frame = Frame(centre, rich: true) with { Time = time };
            _batch.Begin();
            wilds.DrawGround(_batch, world, world.TileSize, lights, in frame, 0.4f, steadyLights: false, still: false);
            SkyFrame sky = Above(frame, night: 1f);
            wilds.DrawAbove(_batch, in sky);
            wilds.CollectLights(lights, in sky);
            _batch.End();
        }

        AllocationResult window = AllocationProbe.Measure(300, warmupIterations: 600, _ => Draw());

        window.Bytes.Should().Be(0L, window.ToString());
    }

    private static MapProp Tree(Vector2 position) =>
        default(MapProp) with { Type = MapPropKind.OakTree, WorldPositionX = position.X, WorldPositionY = position.Y, Radius = 30f, CanopyRadius = 34f };

    private static WildsFrame Frame(Vector2 centre, bool rich)
    {
        Vector2 half = new(ViewWidth * 0.5f, ViewHeight * 0.5f);
        return new WildsFrame(1f, rich, Submerged: false, centre - half, centre + half, centre);
    }

    // What moves over the ground of a frame, under a dry sky of the given night.
    private static SkyFrame Above(in WildsFrame frame, float night) =>
        new(frame.Time, night, night, 0f, 0f, 0f, MoonPhase.FullMoon, night, 0, frame.Rich, ReduceFlashes: false, ReduceMotion: false, Wind: default);

    private static (ChunkWorld2D World, Vector2 Centre) Ground(int tileX, int tileY)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        Vector2 centre = new(tileX * world.TileSize, tileY * world.TileSize);
        world.UpdateAroundPosition(centre, chunkRadius: 2);
        return (world, centre);
    }

    // Four vertices are one quad.
    private int Quads() => BatchContents.VertexCount(_batch) / 4;
}
