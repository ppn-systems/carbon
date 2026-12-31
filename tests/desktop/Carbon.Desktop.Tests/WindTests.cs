// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.Structures.Lighting;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>One wind for every client (docs/art/look.md, one wind): a clock that follows the server's time.</summary>
public sealed class WindTests
{
    private const float Frame = 1f / 60f;

    [Fact]
    public void With_reduced_motion_no_leaf_is_carried_and_the_rest_of_the_wind_stays()
    {
        WindField wind = new(3f, 1f);
        WorldFrame moving = new() { Wind = wind };
        WorldFrame still = new() { Wind = wind, Feel = new ImpactFeelOptions(ReduceMotion: true) };

        moving.LeafWind.Should().Be(wind);
        still.LeafWind.Strength.Should().Be(0f);
        still.Wind.Should().Be(wind);
    }

    [Fact]
    public void Two_clients_that_started_apart_see_one_wind()
    {
        WindClock early = new();
        WindClock late = new();
        double server = 5000.0;
        for (int i = 0; i < 600; i++)
        {
            early.Advance(Frame, server);
            server += Frame;
        }

        for (int i = 0; i < 60; i++)
        {
            early.Advance(Frame, server);
            late.Advance(Frame, server);
            server += Frame;
        }

        late.Time.Should().BeApproximately(early.Time, 0.01f);
        Vector2 tree = new(40_000f, -7_000f);
        new WindField(late.Time, 0.5f).Sway(tree, 1f).Should().BeApproximately(new WindField(early.Time, 0.5f).Sway(tree, 1f), 0.05f);
    }

    [Fact]
    public void The_wind_does_not_jump_when_the_server_time_is_corrected_or_the_hour_wraps()
    {
        WindClock clock = new();
        double server = 3598.0;
        clock.Advance(Frame, server);
        Vector2 tree = new(1200f, -340f);
        float lean = new WindField(clock.Time, 0.4f).Sway(tree, 1f);
        for (int i = 1; i < 600; i++)
        {
            server += Frame;

            // A correction of most of a second either way, which is closed slowly.
            double heard = server + (i is > 200 and < 400 ? 0.8 : -0.3);
            float before = clock.Time;
            clock.Advance(Frame, heard);
            float passed = (clock.Time - before + WindClock.Period) % WindClock.Period;
            passed.Should().BeInRange(Frame * 0.93f, Frame * 1.07f, $"the clock never jumps nor runs backwards (frame {i})");
            float now = new WindField(clock.Time, 0.4f).Sway(tree, 1f);
            MathF.Abs(now - lean).Should().BeLessThan(0.35f, $"the hour wraps unseen (frame {i})");
            lean = now;
        }
    }

    [Fact]
    public void A_gap_of_more_than_a_second_is_jumped()
    {
        WindClock clock = new();
        clock.Advance(Frame, 100.0);
        clock.Time.Should().BeApproximately(100f, 0.01f);
        clock.Advance(Frame, 700.0);
        clock.Time.Should().BeApproximately(700f, 0.01f);
    }

    [Fact]
    public void A_server_time_heard_once_runs_on_between_two_words()
    {
        WindClock clock = new();
        for (int i = 0; i < 600; i++)
        {
            clock.Advance(Frame, 100.0);
        }

        clock.Time.Should().BeApproximately(100f + (599 * Frame), 0.02f, "a still world sends no news for seconds");
    }

    [Fact]
    public void Offline_the_wind_runs_on()
    {
        WindClock clock = new();
        clock.Advance(1f, null);
        clock.Advance(1f, null);
        clock.Time.Should().Be(2f);
    }

    [Fact]
    public void Smoke_leans_with_the_wind_and_stands_straight_under_a_roof()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), tileSize: 32f);
        world.UpdateAroundPosition(Vector2.Zero, chunkRadius: 1, evictionRadius: 2);
        for (int i = 2; i <= 8; i++)
        {
            world.Buildings.ForcePlaceStructure(i, 2, StructureKind.WoodWall);
            world.Buildings.ForcePlaceStructure(i, 8, StructureKind.WoodWall);
            world.Buildings.ForcePlaceStructure(2, i, StructureKind.WoodWall);
            world.Buildings.ForcePlaceStructure(8, i, StructureKind.WoodWall);
        }

        world.Buildings.ForcePlaceStructure(5, 5, StructureKind.Campfire);
        world.Buildings.ForcePlaceStructure(20, 5, StructureKind.Campfire);
        world.Buildings.Roofs.IsRoofedAt(5, 5).Should().BeTrue("the fire stands in a closed room");
        world.Buildings.Roofs.IsRoofedAt(20, 5).Should().BeFalse();

        WindField wind = new(12f, 1f);
        float indoors = SmokeMiddle(world, wind, 5) - (5 * 32f) - 16f;
        float outdoors = SmokeMiddle(world, wind, 20) - (20 * 32f) - 16f;

        MathF.Abs(indoors).Should().BeLessThan(3f, "smoke in a room rises straight");
        outdoors.Should().BeGreaterThan(indoors + 6f, "the wind carries the smoke of a fire in the open east");
    }

    // The mean x of the smoke of the fire on a tile of row 5, over the pictures of its cycle.
    private static float SmokeMiddle(ChunkWorld2D world, in WindField wind, int tile)
    {
        StationFires fires = new();
        using GeometryCapture capture = new();
        List<PointLight> lights = [];
        RectangleF view = new(tile * 32f, 5 * 32f, 32f, 32f);
        uint smoke = GeometryCapture.Packed(new ColorRgba(0x94, 0xA3, 0xB8));
        float sum = 0f;
        int count = 0;
        for (int i = 0; i < 64; i++)
        {
            FireScene scene = new(i * 0.1f, 1.5f, 0f, true, false, false, false, wind);
            foreach (VertexColor vertex in capture.Draw(b => fires.Draw(b, world, lights, in view, in scene)))
            {
                if ((vertex.Color & 0x00FFFFFF) == (smoke & 0x00FFFFFF) && MathF.Abs(vertex.Position.X - ((tile + 0.5f) * 32f)) < 90f)
                {
                    sum += vertex.Position.X;
                    count++;
                }
            }
        }

        count.Should().BeGreaterThan(0, "the fire smokes");
        return sum / count;
    }
}
