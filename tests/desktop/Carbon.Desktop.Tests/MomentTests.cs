// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Moments;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Config;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A breakthrough at a player's feet: who it plays for, what it shows at which age and what it costs.</summary>
public sealed class MomentTests
{
    private const float ArtPixel = 1.5f;
    private const int MostVertices = 700;

    private static readonly PowerRealmConfig s_realms = new()
    {
        Tiers = [new() { Tier = 1, MinPower = 0UL }, new() { Tier = 2, MinPower = 100UL }, new() { Tier = 3, MinPower = 500UL }],
    };

    private static readonly Vector2 s_hero = new(200f, 200f);
    private static readonly ColorRgba s_accent = new(214, 122, 62);

    [Fact]
    public void A_breakthrough_is_a_pure_function_of_its_age()
    {
        BreakthroughMoment early = At(0.1f);
        early.Should().Be(At(0.1f));
        early.Gather.Should().BeApproximately(0.4f, 0.001f);
        early.RingRadius.Should().Be(0f);

        BreakthroughMoment open = At(0.5f);
        open.Gather.Should().Be(-1f);
        open.RingRadius.Should().BeInRange(1f, BreakthroughMoment.RingTiles);
        open.HasMotes.Should().BeTrue();

        At(BreakthroughMoment.RingGoneAt).RingRadius.Should().Be(0f);
        At(0f).Light.Should().Be(BreakthroughMoment.LightIntensity);
        At(BreakthroughMoment.LightGoneAt).Light.Should().Be(0f);

        BreakthroughWatch watch = new();
        Frame(watch, hero: 0UL);
        Frame(watch, hero: 100UL);
        watch.Age(BreakthroughMoment.Seconds);
        watch.Count.Should().Be(0, "the moment is over");
    }

    [Fact]
    public void Reduced_flashes_leave_no_light_in_a_moment()
    {
        for (float age = 0f; age < BreakthroughMoment.Seconds; age += 0.05f)
        {
            new BreakthroughMoment(age, false, ReduceFlashes: true, false).Light.Should().Be(0f);
        }

        new BreakthroughMoment(0.4f, false, ReduceFlashes: true, false).RingOpacity.Should().BeApproximately(At(0.4f).RingOpacity * 0.5f, 0.001f);
    }

    [Fact]
    public void Reduced_motion_draws_nothing_in_and_opens_no_ring()
    {
        for (float age = 0f; age < BreakthroughMoment.Seconds; age += 0.05f)
        {
            BreakthroughMoment still = new(age, ReduceMotion: true, false, false);
            still.Gather.Should().Be(-1f);
            still.RingRadius.Should().Be(0f);
            still.GlowTiles.Should().Be(At(BreakthroughMoment.GlowGoneAt).GlowTiles, "the pool only fades");
        }
    }

    [Fact]
    public void Low_has_neither_motes_nor_light()
    {
        BreakthroughMoment low = new(0.5f, false, false, Low: true);

        low.HasMotes.Should().BeFalse();
        low.Light.Should().Be(0f);
        low.RingRadius.Should().BeGreaterThan(0f);
    }

    [Fact]
    public void A_realm_seen_for_the_first_time_is_not_a_breakthrough_and_a_rise_is()
    {
        BreakthroughWatch watch = new();

        Frame(watch, hero: 600UL);
        watch.Count.Should().Be(0);

        Frame(watch, hero: 600UL, other: 0UL);
        Frame(watch, hero: 600UL, other: 100UL);

        watch.Count.Should().Be(1, "another player's realm rose");
        watch[0].Position.Should().Be(s_hero + new Vector2(64f, 0f));
    }

    [Fact]
    public void A_player_out_of_sight_takes_their_breakthrough_with_them()
    {
        BreakthroughWatch watch = new();
        Frame(watch, hero: 0UL, other: 0UL);
        Frame(watch, hero: 0UL, other: 100UL);

        Frame(watch, hero: 0UL);
        watch.Count.Should().Be(0);
        Frame(watch, hero: 0UL, other: 500UL);

        watch.Count.Should().Be(0, "coming back into sight is a first sight");
    }

    [Fact]
    public void No_more_than_four_breakthroughs_play_at_once()
    {
        BreakthroughWatch watch = new();
        for (int round = 0; round < 2; round++)
        {
            watch.Age(0.1f);
            for (ulong id = 1; id <= 6; id++)
            {
                watch.See(id, round == 0 ? 0UL : 100UL, s_hero, s_realms);
            }

            watch.Forget();
        }

        watch.Count.Should().Be(BreakthroughWatch.Capacity);
    }

    [Fact]
    public void A_breakthrough_stays_in_its_vertex_budget_and_paints_no_body()
    {
        using HeadlessGeometry geometry = new(ArtPixel);
        PixelQuad[] ground = new PixelQuad[PixelSurface.MaxQuads];
        PixelQuad[] air = new PixelQuad[PixelSurface.MaxQuads];
        for (float age = 0f; age < BreakthroughMoment.Seconds; age += 1f / 60f)
        {
            BreakthroughMoment moment = At(age);
            geometry.Clear();
            Paint(geometry, in moment);
            geometry.VertexCount.Should().BeLessThanOrEqualTo(MostVertices, "at {0} s", age);

            PixelSurface under = new(ground, ArtPixel);
            BreakthroughPainter.Ground(ref under, in moment, s_hero, s_accent);
            under.Asked.Should().BeLessThanOrEqualTo(PixelSurface.MaxQuads);

            PixelSurface over = new(air, ArtPixel);
            BreakthroughPainter.Air(ref over, in moment, s_hero, s_accent);
            for (int i = 0; i < over.Quads; i++)
            {
                float left = (air[i].X * ArtPixel) - s_hero.X;
                float right = ((air[i].X + air[i].Width) * ArtPixel) - s_hero.X;
                (right <= -6f || left >= 6f).Should().BeTrue("a mote at {0} s is beside the figure, not on it", age);
            }
        }
    }

    [Fact]
    public void Moments_allocate_nothing_in_a_frame()
    {
        using HeadlessGeometry geometry = new(ArtPixel);
        BreakthroughWatch watch = new();
        Frame(watch, hero: 0UL, other: 0UL);
        Frame(watch, hero: 100UL, other: 100UL);

        void Play()
        {
            Frame(watch, hero: 100UL, other: 100UL);
            geometry.Clear();
            BreakthroughMoment moment = At(0.5f);
            Paint(geometry, in moment);
        }

        AllocationProbe.Measure(120, warmupIterations: 120, _ => Play()).Bytes.Should().Be(0);
    }

    private static BreakthroughMoment At(float age) => new(age, false, false, false);

    private static void Paint(HeadlessGeometry geometry, in BreakthroughMoment moment)
    {
        PixelSurface under = new(geometry.Batch);
        BreakthroughPainter.Ground(ref under, in moment, s_hero, s_accent);
        PixelSurface over = new(geometry.Batch);
        BreakthroughPainter.Air(ref over, in moment, s_hero, s_accent);
    }

    private static void Frame(BreakthroughWatch watch, ulong hero, ulong? other = null)
    {
        watch.Age(1f / 600f);
        watch.See(BreakthroughWatch.Hero, hero, s_hero, s_realms);
        if (other is ulong power)
        {
            watch.See(7UL, power, s_hero + new Vector2(64f, 0f), s_realms);
        }

        watch.Forget();
    }
}
