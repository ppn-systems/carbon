// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Common;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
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
        SkyFrame sky = new(time, night ? 1f : 0f, 0f, rain, 0f, 0f, default, 0f, 0, true, false, reduceMotion, BiomeKind.LushPlains);
        RectangleF view = new(1000f, 2000f, 656f, 369f);

        int vertices = capture.Draw(batch => birds.Draw(batch, in sky, in view)).Count;

        (vertices > 0).Should().Be(expected);
        vertices.Should().BeLessThanOrEqualTo(96 * 4 * 4);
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
