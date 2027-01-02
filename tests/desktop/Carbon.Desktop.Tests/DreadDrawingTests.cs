// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Gameplay.Underworld;
using Carbon.App.Rendering.Atmospherics.Dread;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Composition;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.World.Frame;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What of a sign is drawn, on which ground, with which settings.</summary>
public sealed class DreadDrawingTests
{
    private const float Tile = 32f;

    // The Glowcap Forest, as the pictures of prompt 477 take it.
    private const int HeroX = 208;
    private const int HeroY = 144;

    private static readonly Vector2 s_hero = new(HeroX * Tile, HeroY * Tile);

    [Fact]
    public void No_sign_stands_by_anyone_on_a_prop_or_where_one_aims()
    {
        ChunkWorld2D world = Underworld();
        DreadGround ground = new();
        List<RemoteEntityView> others = [];
        ground.Take(world, others, Vector2.Zero);
        (int x, int y) = First(ground);
        Vector2 middle = new((x + 0.5f) * Tile, (y + 0.5f) * Tile);

        ground.Take(world, others, middle);
        ground.IsClear(x, y).Should().BeFalse("the hero aims there");

        others.Add(new RemoteEntityView(
            5UL, EntityKind.Monster, "slime", middle + new Vector2(2f * Tile, 0f), Vector2.Zero, 8f, 30f, 30f));
        ground.Take(world, others, Vector2.Zero);
        ground.IsClear(x, y).Should().BeFalse("a creature stands beside it");

        others.Clear();
        MapProp prop = FirstProp(world);
        ground.IsClear((int)MathF.Floor(prop.WorldPosition.X / Tile), (int)MathF.Floor(prop.WorldPosition.Y / Tile))
            .Should().BeFalse("a prop stands there");
    }

    [Fact]
    public void Reduced_motion_draws_nothing_that_passes_or_stirs()
    {
        using GeometryCapture capture = new();
        WorldFrame frame = Frame(Underworld(), new ImpactFeelOptions(ReduceMotion: true));
        int floor = capture.Draw(batch => DreadPainter.DrawGround(in frame, batch, default)).Count;

        foreach (SignKind kind in new[] { SignKind.Shape, SignKind.Ripple })
        {
            DreadView dread = Running(kind, 1f);
            capture.Draw(batch => DreadPainter.DrawGround(in frame, batch, in dread)).Count.Should().Be(floor, $"{kind} is only heard");
        }

        // The glints begin a pass of their own, which here would fail inside this one.
        DreadView reflection = Running(SignKind.LateReflection, 1f);
        capture.Draw(batch => DreadPainter.DrawGlints(in frame, batch, in reflection, new HeroEcho(), default, null)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Either_reduce_setting_leaves_the_glows_and_eyes_without_lids(bool motion, bool flashes)
    {
        using GeometryCapture capture = new();
        ImpactFeelOptions feel = new(ReduceMotion: motion, ReduceFlashes: flashes);
        PointLight glow = new(s_hero + new Vector2(Tile, 0f), 90f, new ColorRgba(90, 220, 200), 0.8f);
        List<PointLight> lights = [glow];
        DreadView dark = Running(SignKind.GlowcapsDark, 2f);

        DreadPainter.DimLights(lights, in dark, Tile, feel);

        lights[0].Should().Be(glow);
        Sign opening = Running(SignKind.Eyes, 0.1f).Sign;
        Sign open = Running(SignKind.Eyes, 3f).Sign;
        VertexColor[] first = [.. capture.Draw(batch => EyesSign.Draw(batch, in opening, 2f, still: true, 1f))];
        capture.Draw(batch => EyesSign.Draw(batch, in open, 2f, still: true, 1f)).Should().Equal(first);
    }

    [Fact]
    public void The_carried_light_sinks_and_comes_back_unless_flashes_are_reduced()
    {
        PlayerLightProfile light = new(130f, new ColorRgba(255, 206, 150), 0.6f, false, false);
        DreadView low = Running(SignKind.LanternSinks, 0.9f);

        DreadPainter.Carried(in light, in low, ImpactFeelOptions.Default).Intensity.Should().BeLessThan(0.4f);
        DreadPainter.Carried(in light, in low, new ImpactFeelOptions(ReduceFlashes: true)).Should().Be(light);
        DreadView back = Running(SignKind.LanternSinks, 1.8f);
        DreadPainter.Carried(in light, in back, ImpactFeelOptions.Default).Intensity.Should().BeApproximately(0.6f, 0.001f);
    }

    [Fact]
    public void What_the_echo_tells_is_how_the_hero_stood_a_moment_ago()
    {
        HeroEcho echo = new();
        for (int i = 0; i < 100; i++)
        {
            echo.Note(new Vector2(i, 0f), Vector2.UnitX, moving: true, 0.05f);
        }

        echo.Ago(0f).Position.X.Should().Be(99f);
        echo.Ago(1f).Position.X.Should().BeApproximately(79f, 1.5f);
        echo.Forget();
        echo.Note(new Vector2(5f, 0f), Vector2.UnitY, moving: false, 0.05f);
        echo.Ago(2f).Position.X.Should().Be(5f, "nothing older is kept");
    }

    [Fact]
    public void A_ring_is_drawn_on_water_only()
    {
        using GeometryCapture capture = new();
        ChunkWorld2D world = Underworld();
        WorldFrame frame = Frame(world, ImpactFeelOptions.Default);
        int floor = capture.Draw(batch => DreadPainter.DrawGround(in frame, batch, default)).Count;
        DreadView onDryGround = Running(SignKind.Ripple, 1f);

        capture.Draw(batch => DreadPainter.DrawGround(in frame, batch, in onDryGround)).Count.Should().Be(floor);
    }

    [Fact]
    public void No_cell_of_a_ring_at_the_shore_lies_on_land()
    {
        using GeometryCapture capture = new();
        ChunkWorld2D world = Underworld();
        Vector2 lake = new(-70f * Tile, 34f * Tile);
        world.UpdateAroundPosition(lake, chunkRadius: 3, evictionRadius: 5);
        WorldFrame frame = Frame(world, ImpactFeelOptions.Default) with
        {
            View = new ViewBounds(lake.X - 320f, lake.Y - 180f, lake.X + 320f, lake.Y + 180f),
        };
        Vector2 shore = Shore(world, -70, 34);
        DreadView ring = new(true, 1f, new Sign(SignKind.Ripple, shore, Vector2.UnitX, 1.5f, 8f, 2u), false);
        int floor = capture.Draw(batch => DreadPainter.DrawGround(in frame, batch, default)).Count;

        VertexColor[] cells = [.. capture.Draw(batch => DreadPainter.DrawGround(in frame, batch, in ring)).Skip(floor)];

        cells.Should().NotBeEmpty("part of the ring is on the water");
        cells.Should().OnlyContain(vertex => WetAt(world, vertex.Position));
    }

    // The middle of the water tile nearest to the given one that has land beside it.
    private static Vector2 Shore(ChunkWorld2D world, int fromX, int fromY)
    {
        for (int reach = 0; reach < 20; reach++)
        {
            for (int x = fromX - reach; x <= fromX + reach; x++)
            {
                for (int y = fromY - reach; y <= fromY + reach; y++)
                {
                    if (OpenFloor.IsWater(world, x, y) && !OpenFloor.IsWater(world, x + 1, y))
                    {
                        return new Vector2((x + 0.5f) * Tile, (y + 0.5f) * Tile);
                    }
                }
            }
        }

        throw new InvalidOperationException("No shore near the lake.");
    }

    // A corner on the far edge of a cell belongs to the tile it closes.
    private static bool WetAt(ChunkWorld2D world, Vector2 point)
    {
        for (int dx = 0; dx <= 1; dx++)
        {
            for (int dy = 0; dy <= 1; dy++)
            {
                int x = (int)MathF.Floor((point.X - (dx * 0.02f)) / Tile);
                int y = (int)MathF.Floor((point.Y - (dy * 0.02f)) / Tile);
                if (OpenFloor.IsWater(world, x, y))
                {
                    return true;
                }
            }
        }

        return false;
    }

    [Fact]
    public void A_frame_with_a_sign_running_allocates_nothing()
    {
        using GeometryCapture capture = new();
        ChunkWorld2D world = Underworld();
        WorldFrame frame = Frame(world, ImpactFeelOptions.Default);
        DreadGround ground = new();
        List<RemoteEntityView> others = [];
        PlayerLightProfile light = new(130f, new ColorRgba(255, 206, 150), 0.6f, false, false);
        List<PointLight> lights = [new(s_hero, 90f, new ColorRgba(90, 220, 200), 0.8f)];
        DreadView[] running =
        [
            Running(SignKind.Shape, 1f), Running(SignKind.Ripple, 1f), Running(SignKind.Eyes, 1f),
            Running(SignKind.LateReflection, 1f), Running(SignKind.GlowcapsDark, 2f), Running(SignKind.LanternSinks, 0.9f),
        ];
        HeroEcho echo = new();
        capture.Batch.Begin();

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 600, i =>
        {
            DreadView dread = running[i % running.Length];
            ground.Take(world, others, s_hero);
            _ = ground.IsClear(HeroX + (i % 7), HeroY);
            DreadPainter.DrawGround(in frame, capture.Batch, in dread);
            DreadPainter.DimLights(lights, in dread, Tile, ImpactFeelOptions.Default);
            _ = DreadPainter.Carried(in light, in dread, ImpactFeelOptions.Default);
            capture.Batch.End();
            DreadPainter.DrawGlints(in frame, capture.Batch, in dread, echo, default, null);
            capture.Batch.Begin();
        });

        window.Bytes.Should().Be(0, $"signs are drawn every frame ({window})");
    }

    [Fact]
    public void The_watch_over_a_hero_under_the_ground_allocates_nothing_and_stays_quiet_above_it()
    {
        StillWorld surface = new();
        DreadWatch above = new(surface, surface, surface, 3u);
        above.Advance(Vector2.Zero, 0.05f);
        above.View.Should().Be(default(DreadView));

        StillWorld below = new(HeroX, HeroY, new UnderworldWorldGenerator(new ProceduralWorldGenerator(1337UL)));
        below.Entities.Clear();
        DreadWatch watch = new(below, below, below, 3u);

        AllocationResult window = AllocationProbe.Measure(2000, warmupIterations: 2000, _ => watch.Advance(Vector2.Zero, 0.1f));

        window.Bytes.Should().Be(0, $"the dread is watched every frame ({window})");
        watch.View.Below.Should().BeTrue();
        watch.View.Level.Should().BeGreaterThan(0f);
        watch.Current.Level.Should().Be(watch.View.Level, "there is one dread");
    }

    private static ChunkWorld2D Underworld()
    {
        ChunkWorld2D world = new(new UnderworldWorldGenerator(new ProceduralWorldGenerator(1337UL)), Tile);
        world.UpdateAroundPosition(s_hero, chunkRadius: 3, evictionRadius: 5);
        return world;
    }

    private static WorldFrame Frame(ChunkWorld2D world, ImpactFeelOptions feel) => new()
    {
        Chunks = world,
        View = new ViewBounds(s_hero.X - 320f, s_hero.Y - 180f, s_hero.X + 320f, s_hero.Y + 180f),
        ViewProj = Matrix4x4.Identity,
        Feel = feel,
    };

    private static DreadView Running(SignKind kind, float age) =>
        new(true, 1f, new Sign(kind, s_hero, Vector2.UnitX, age, kind == SignKind.LanternSinks ? 1.8f : 8f, 2u), false);

    private static (int X, int Y) First(DreadGround ground)
    {
        for (int x = HeroX - 20; x < HeroX + 20; x++)
        {
            for (int y = HeroY - 20; y < HeroY + 20; y++)
            {
                if (ground.IsClear(x, y))
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException("No open floor about the hero.");
    }

    private static MapProp FirstProp(ChunkWorld2D world)
    {
        int chunkX = Chunk2D.ToChunkCoord(HeroX);
        int chunkY = Chunk2D.ToChunkCoord(HeroY);
        for (int y = chunkY - 2; y <= chunkY + 2; y++)
        {
            for (int x = chunkX - 2; x <= chunkX + 2; x++)
            {
                if (world.Chunks.TryGet(x, y, out Chunk2D? chunk) && chunk is not null && chunk.Props.Count > 0)
                {
                    return chunk.Props[0];
                }
            }
        }

        throw new InvalidOperationException("No prop about the hero.");
    }
}
