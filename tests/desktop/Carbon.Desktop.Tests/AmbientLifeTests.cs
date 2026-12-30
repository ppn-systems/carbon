// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Desktop.Rendering.Composition;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Ambient life (docs/art/graphics-quality.md): bird flocks cross the view by day, with ground shadows, and keep to
/// clear daylight.
/// </summary>
public sealed class AmbientLifeTests
{
    [Fact]
    public void DayActivity_ClearNoon_IsFull_NightAndStormAreEmpty()
    {
        AmbientLife.DayActivity(0f, 0f).Should().Be(1f);
        AmbientLife.DayActivity(1f, 0f).Should().Be(0f, "birds roost at night (fireflies take over)");
        AmbientLife.DayActivity(0f, 1f).Should().Be(0f, "and shelter from heavy rain");
    }

    [Fact]
    public void FlocksIn_AStillViewer_SeesAboutOneGroupAMinute()
    {
        RectangleF view = new(1000f, 2000f, 656f, 369f);
        Span<Flock> flocks = stackalloc Flock[4];
        List<int> seen = [];
        for (int frame = 0; frame < 6000; frame++)
        {
            int count = AmbientLife.FlocksIn(in view, frame * 0.1f, flocks);
            for (int i = 0; i < count; i++)
            {
                if (!seen.Contains(flocks[i].Number))
                {
                    seen.Add(flocks[i].Number);
                }
            }
        }

        // Ten minutes over a view that lies in one band and at times in two.
        seen.Count.Should().BeInRange(8, 22);
    }

    [Fact]
    public void FlocksIn_AFlock_CrossesEastwardInAGroupOfThreeToFive()
    {
        (Flock first, float time) = FindFlock();
        RectangleF view = new(1000f, 2000f, 656f, 369f);
        Span<Flock> flocks = stackalloc Flock[4];
        int count = AmbientLife.FlocksIn(in view, time + 1f, flocks);

        first.Birds.Should().BeInRange(3, AmbientLife.MaxBirds);
        Flock later = flocks[..count].ToArray().Single(f => f.Number == first.Number);
        later.Leader.X.Should().BeApproximately(first.Leader.X + AmbientLife.GlidePerSecond, 0.5f);
    }

    [Fact]
    public void Birds_do_not_fly_under_water_or_in_a_cave()
    {
        AmbientLife.Seen(WorldKind.Overworld, SwimState.Diving).Should().BeFalse();
        AmbientLife.Seen(WorldKind.Dungeon, default).Should().BeFalse();
        AmbientLife.Seen(WorldKind.TownHub, default).Should().BeFalse("a town in the sky has flocks of its own");
        AmbientLife.Seen(WorldKind.Overworld, default).Should().BeTrue();
        AmbientLife.Flies(BiomeKind.Cavern).Should().BeFalse();
        AmbientLife.Flies(BiomeKind.FrozenTundra).Should().BeFalse();
        AmbientLife.Flies(BiomeKind.LushPlains).Should().BeTrue();
        AmbientLife.Flies(BiomeKind.BeachSand).Should().BeTrue();
        AmbientLife.Flies(BiomeKind.Savanna).Should().BeTrue();
        AmbientLife.Flies(null).Should().BeFalse();
    }

    [Theory]
    [InlineData(false, false, 0f, true)]
    [InlineData(true, false, 0f, false)]
    [InlineData(false, true, 0f, false)]
    public void Draw_BirdsKeepAwayAtNightAndWithReducedMotion(bool night, bool reduceMotion, float rain, bool expected)
    {
        using GeometryCapture capture = new();
        LandBirdPainter birds = new();
        (_, float time) = FindFlock();
        SkyFrame sky = new(time, night ? 1f : 0f, 0f, rain, 0f, 0f, default, 0f, 0, true, false, reduceMotion, FlockShare: 1f, Wind: default);
        RectangleF view = new(1000f, 2000f, 656f, 369f);

        int vertices = capture.Draw(batch => birds.Draw(batch, in sky, in view)).Count;

        (vertices > 0).Should().Be(expected);
        Span<Flock> flocks = stackalloc Flock[4];
        vertices.Should().BeLessThanOrEqualTo(160 * AmbientLife.FlocksIn(in view, time, flocks), "a group holds 160 vertices at most");
    }

    [Fact]
    public void PlaceOf_TheFollowers_FlyBehindTheirLeader()
    {
        (Flock flock, float time) = FindFlock();
        Vector2 leader = AmbientLife.PlaceOf(in flock, 0, time);

        for (int bird = 1; bird < flock.Birds; bird++)
        {
            Vector2 follower = AmbientLife.PlaceOf(in flock, bird, time);
            follower.X.Should().BeLessThan(leader.X, $"bird {bird} trails a flock that flies east");
            Vector2.Distance(follower, leader).Should().BeLessThan(60f, "the flock stays together");
        }
    }

    [Fact]
    public void DrawShadows_TheShadowOfABird_LiesFourTilesSouthEast()
    {
        using GeometryCapture capture = new();
        LandBirdPainter birds = new();
        (_, float time) = FindFlock();
        SkyFrame sky = new(time, 0f, 0f, 0f, 0f, 0f, default, 0f, 0, true, false, false, FlockShare: 1f, Wind: default);
        RectangleF view = new(900f, 1900f, 900f, 600f);

        IReadOnlyList<Carbon.Graphics.Batching.Vertices.VertexColor> flying = capture.Draw(batch => birds.Draw(batch, in sky, in view));
        List<Vector2> thrown = [.. capture.Draw(batch => birds.DrawShadows(batch, in sky, in view, 32f)).Select(v => v.Position)];

        Vector2 offset = AmbientLife.ShadowOffset(32f);
        offset.X.Should().Be(offset.Y).And.BeApproximately(4f * 32f / MathF.Sqrt(2f), 0.5f);
        flying.Should().NotBeEmpty();
        flying.Should().OnlyContain(v => thrown.Any(s => Vector2.Distance(s, v.Position + offset) < 2f));
    }

    [Theory]
    [InlineData(1f, true)]
    [InlineData(0.5f, true)]
    [InlineData(0f, false)]
    public void Draw_AFlock_FadesWithTheShareOfItsLand(float share, bool expected)
    {
        using GeometryCapture capture = new();
        LandBirdPainter birds = new();
        (_, float time) = FindFlock();
        SkyFrame sky = new(time, 0f, 0f, 0f, 0f, 0f, default, 0f, 0, true, false, false, FlockShare: share, Wind: default);
        RectangleF view = new(1000f, 2000f, 656f, 369f);

        IReadOnlyList<Carbon.Graphics.Batching.Vertices.VertexColor> vertices = capture.Draw(batch => birds.Draw(batch, in sky, in view));

        (vertices.Count > 0).Should().Be(expected);
        if (expected)
        {
            vertices.Max(v => (byte)(v.Color >> 24)).Should().BeCloseTo((byte)(255 * 0.95f * share), 2);
        }
    }

    [Fact]
    public void SkyTint_NoonSunsetMidnight_BlueWarmCoolAndWraps()
    {
        ColorRgba noon = AmbientAnimator.SkyTint(12f);
        ColorRgba sunset = AmbientAnimator.SkyTint(18.5f);
        ColorRgba midnight = AmbientAnimator.SkyTint(0f);

        noon.B.Should().BeGreaterThan(noon.R, "open water reflects a blue noon sky");
        sunset.R.Should().BeGreaterThan(sunset.B, "the sea turns gold at sunset");
        midnight.B.Should().BeGreaterThan(midnight.R);
        (midnight.R + midnight.G + midnight.B).Should().BeLessThan(noon.R + noon.G + noon.B, "night water is darker");
        AmbientAnimator.SkyTint(24f + 12f).Should().Be(noon);
    }

    [Fact]
    public void FlocksIn_EveryFrame_AllocatesNothing()
    {
        AllocationResult window = AllocationProbe.Measure(3000, warmupIterations: 3000, i =>
        {
            Span<Flock> flocks = stackalloc Flock[4];
            RectangleF view = new(1000f, 2000f, 656f, 369f);
            _ = AmbientLife.FlocksIn(in view, i * 0.05f, flocks);
        });

        window.Bytes.Should().Be(0, $"every flock is placed every frame ({window})");
    }

    [Fact]
    public void LifeClock_ServerOwnsTheHour_KeepsBirdsFlying()
    {
        // Online the server owns the hour and the weather clock stands still (#223); birds must not freeze with it.
        WorldSky atmosphere = new(11f, 1440f, forcedRain: false);
        atmosphere.Advance(new ServerSky(11f), 1f / 60f, 1f);
        float before = atmosphere.Clock.AnimationTime;

        for (int frame = 0; frame < 60; frame++)
        {
            atmosphere.Advance(new ServerSky(11f), 1f / 60f, 1f);
        }

        (atmosphere.Clock.AnimationTime - before).Should().BeApproximately(1f, 1e-3f, "a second of online frames moves the flocks a second on");
    }

    // A flock and a time at which its leader is well inside the view.
    private static (Flock Flock, float Time) FindFlock()
    {
        RectangleF view = new(1000f, 2000f, 656f, 369f);
        Span<Flock> flocks = stackalloc Flock[4];
        for (float time = 0f; time < 600f; time += 0.5f)
        {
            int count = AmbientLife.FlocksIn(in view, time, flocks);
            for (int i = 0; i < count; i++)
            {
                if (flocks[i].Leader.X is > 1200f and < 1500f && flocks[i].Leader.Y is > 2000f and < 2369f)
                {
                    return (flocks[i], time);
                }
            }
        }

        throw new InvalidOperationException("no flock crossed in ten minutes");
    }
}
