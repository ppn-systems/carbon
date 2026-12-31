// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.Rendering.World.Weathering.Trails;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Drips, prints, breath and the edge snow lies on (prompt 304 D8, D9, D10, D11).</summary>
public sealed class WeatherMarkTests
{
    private const float Step = 1f / 30f;

    [Theory]
    [InlineData(DripTimetable.EaveSeconds)]
    [InlineData(DripTimetable.CrownSeconds)]
    public void Eaves_drip_after_the_rain_and_then_stop(float driesIn)
    {
        int raining = Drops(sinceRain: 0f, driesIn);
        int drying = Drops(sinceRain: driesIn * 0.8f, driesIn);

        raining.Should().BeInRange(60 * 12 * 10 / 16, (60 * 12 * 10 / 9) + 12, "each of twelve places lets one go every 0.9 to 1.6 s");
        drying.Should().BeInRange(1, raining / 3, "the pauses grow as the roof runs dry");
        Drops(sinceRain: driesIn, driesIn).Should().Be(0);
        Drops(sinceRain: float.PositiveInfinity, driesIn).Should().Be(0);
    }

    [Fact]
    public void Prints_fill_faster_in_snowfall_and_a_teleport_leaves_none()
    {
        PrintTrail still = Walked(across: 140f);
        PrintTrail snowed = Walked(across: 140f);
        still.Count.Should().Be(10, "one every 14 units");

        still.Step([], 9f, falling: false);
        snowed.Step([], 9f, falling: true);
        still.Count.Should().Be(10);
        snowed.Count.Should().Be(0);
        still.Step([], 17f, falling: false);
        still.Count.Should().Be(0);

        PrintTrail jumped = new();
        jumped.Step([Walking(Vector2.Zero)], Step, falling: false);
        jumped.Step([Walking(new Vector2(49f, 0f))], Step, falling: false);
        jumped.Count.Should().Be(0);
    }

    [Fact]
    public void Prints_stay_on_one_ring_and_none_come_from_who_is_not_on_foot()
    {
        Walked(across: 14f * (PrintTrail.Most + 20)).Count.Should().Be(PrintTrail.Most);

        PrintTrail riding = new();
        for (int i = 0; i <= 20; i++)
        {
            riding.Step([Walking(new Vector2(i * 7f, 0f)) with { Tread = Tread.None }], Step, falling: false);
        }

        riding.Count.Should().Be(0);
    }

    [Theory]
    [InlineData(BiomeKind.FrozenTundra, 1)]
    [InlineData(BiomeKind.BeachSand, 2)]
    [InlineData(BiomeKind.DuneDesert, 2)]
    [InlineData(BiomeKind.MistySwamp, 3)]
    [InlineData(BiomeKind.LushPlains, 0)]
    public void Sand_and_mud_keep_prints_and_grass_does_not(BiomeKind biome, int soil)
    {
        SoilRule.Of(biome).Should().Be((Soil)soil);

        PrintTrail trail = new();
        for (float x = 0f; x <= 56f; x += 2f)
        {
            trail.Step([Walking(new Vector2(x, 0f)) with { Soil = (Soil)soil }], 0f, falling: false);
        }

        trail.Count.Should().Be(soil == 0 ? 0 : 4);
    }

    [Theory]
    [InlineData(2, false, false, 20f)]
    [InlineData(2, false, true, 40f)]
    [InlineData(2, true, false, 10f)]
    [InlineData(3, false, false, 40f)]
    [InlineData(3, true, false, 10f)]
    public void The_ground_closes_a_print_in_its_own_time(int soil, bool falling, bool wetSand, float seconds)
    {
        PrintTrail trail = new();
        for (float x = 0f; x <= 28f; x += 2f)
        {
            trail.Step([Walking(new Vector2(x, 0f)) with { Soil = (Soil)soil }], 0f, falling: false);
        }

        trail.Step([], seconds - 0.5f, falling, wetSand);
        trail.Count.Should().Be(2);
        trail.Step([], 1f, falling, wetSand);
        trail.Count.Should().Be(0);
    }

    [Fact]
    public void Four_walkers_who_cross_the_view_keep_their_prints_for_their_time()
    {
        // Four riders cross a screen of 640 units in eight seconds: what they left at the start is still there.
        PrintTrail trail = new();
        Walker[] walkers = new Walker[4];
        RectangleF view = new(0f, -100f, 640f, 200f);
        for (int frame = 0; frame <= 8 * 60; frame++)
        {
            for (int i = 0; i < walkers.Length; i++)
            {
                walkers[i] = Walking(new Vector2(frame * 640f / (8 * 60), i * 20f)) with { Id = (ulong)(i + 1) };
            }

            trail.Step(walkers, Step, falling: false, wetSand: false, view);
        }

        trail.Count.Should().BeInRange(4 * 44, 4 * 46, "one every 14 units, none lost to the ring");
    }

    [Fact]
    public void A_full_ring_gives_up_what_is_out_of_view_first()
    {
        PrintTrail trail = new();
        RectangleF view = new(100_000f, -100f, 640f, 200f);

        // One walker off screen fills the ring, then one walks on screen: all of the latter's prints stay.
        for (float x = 0f; x <= 14f * (PrintTrail.Most + 5); x += 2f)
        {
            trail.Step([Walking(new Vector2(x, 0f))], 0f, falling: false, wetSand: false, view);
        }

        for (float x = 0f; x <= 280f; x += 2f)
        {
            trail.Step([Walking(new Vector2(100_000f + x, 0f)) with { Id = 2UL }], 0f, falling: false, wetSand: false, view);
        }

        using HeadlessGeometry one = new();
        PrintTrail single = new();
        for (float x = 0f; x <= 14f; x += 2f)
        {
            single.Step([Walking(new Vector2(100_000f + x, 0f))], 0f, falling: false, wetSand: false, view);
        }

        PrintPainter.Draw(one.Batch, single.Prints, in view);
        using HeadlessGeometry geometry = new();
        PrintPainter.Draw(geometry.Batch, trail.Prints, in view);
        geometry.Vertices.Length.Should().Be(20 * one.Vertices.Length, "all twenty prints of the walker on screen are kept");
        trail.Count.Should().Be(PrintTrail.Most);
    }

    [Fact]
    public void Each_mouth_breathes_at_its_own_moment()
    {
        int together = 0;
        int puffing = 0;
        for (float time = 0f; time < 60f; time += 0.1f)
        {
            bool one = BreathPainter.TryGetPuff(time, 1UL, out float age);
            bool two = BreathPainter.TryGetPuff(time, 2UL, out _);
            puffing += one ? 1 : 0;
            together += one && two ? 1 : 0;
            if (one)
            {
                age.Should().BeInRange(0f, BreathPainter.Lasts);
            }
        }

        puffing.Should().BeInRange(600 * 9 / 38, (600 * 9 / 26) + 20);
        together.Should().BeLessThan(puffing);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void With_reduced_motion_a_breath_only_fades_where_it_is(bool still)
    {
        float time = 0f;
        while (!BreathPainter.TryGetPuff(time, 1UL, out float age) || age > 0.1f)
        {
            time += 0.02f;
        }

        using HeadlessGeometry geometry = new();
        BreathPainter.Draw(geometry.Batch, [Walking(Vector2.Zero)], time, default, still);
        Vector2 first = geometry.Vertices[0].Position;
        geometry.Clear();
        BreathPainter.Draw(geometry.Batch, [Walking(Vector2.Zero)], time + 0.6f, default, still);

        (geometry.Vertices[0].Position == first).Should().Be(still);
    }

    [Fact]
    public void Snow_lies_on_the_upper_edge_of_a_drawing()
    {
        CompiledVectorShape mound = new(
            VectorShapeKind.Ellipse, VectorBoneId.Root, VectorFacingFilter.Any, Vector2.Zero, new Vector2(12f, 6f), 0f, 0f,
            new ColorRgba(80, 90, 100, 255), false, default, 0f, null);
        CompiledVectorShape shadow = new(
            VectorShapeKind.Ellipse, VectorBoneId.Root, VectorFacingFilter.Any, Vector2.Zero, new Vector2(30f, 30f), 0f, 0f,
            new ColorRgba(0, 0, 0, 40), false, default, 0f, null);

        UpperEdge edge = UpperEdge.Of([shadow, mound]);

        edge.Width.Should().BeApproximately(24f / SnowCaps.Columns, 0.001f);
        edge.Top(2).Should().BeLessThan(edge.Top(0), "the middle of a mound stands higher than its side");
        edge.Top(0).Should().BeApproximately(edge.Top(SnowCaps.Columns - 1), 0.001f);
        edge.Top(2).Should().BeApproximately(-6f, 0.2f, "a faint contact shadow holds no snow");
    }

    private static int Drops(float sinceRain, float driesIn)
    {
        int drops = 0;
        for (uint place = 1; place <= 12; place++)
        {
            bool before = true;
            for (int frame = 0; frame < 60 * 30; frame++)
            {
                bool now = DripTimetable.TryGetDrop(frame * Step, place * 7919u, sinceRain, driesIn, out _);
                drops += now && !before ? 1 : 0;
                before = now;
            }
        }

        return drops;
    }

    private static Walker Walking(Vector2 foot) => new(1UL, foot, foot, Vector2.UnitX, Tread.Foot, Soil.Snow, Breathes: true);

    private static PrintTrail Walked(float across)
    {
        PrintTrail trail = new();
        for (float x = 0f; x <= across; x += 2f)
        {
            trail.Step([Walking(new Vector2(x, 0f))], 0f, falling: false);
        }

        return trail;
    }
}
