// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.Connection;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Gameplay.Underworld;
using Carbon.App.Rendering.Atmospherics.Dread;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Composition;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.VectorArt;
using Carbon.Contracts.Entities.Attacks;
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
    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadOrDefault(TestMachine.Resources)!;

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
    public void A_warning_of_a_monster_is_occupied_ground()
    {
        ChunkWorld2D world = Underworld();
        DreadGround ground = new();
        List<RemoteEntityView> others = [];
        ground.Take(world, others, Vector2.Zero);
        (int x, int y) = First(ground);
        Vector2 middle = new((x + 0.5f) * Tile, (y + 0.5f) * Tile);

        // The shooter stands well off; its shot is aimed at the tile.
        others.Add(Shooter(middle + new Vector2(12f * Tile, 0f), middle, AttackPhase.Windup));
        ground.Take(world, others, Vector2.Zero);
        ground.IsClear(x, y).Should().BeFalse();
        ground.IsWarned(middle).Should().BeTrue();

        others[0] = Shooter(middle + new Vector2(12f * Tile, 0f), middle, AttackPhase.None);
        ground.IsClear(x, y).Should().BeTrue("nothing is warned of");
    }

    [Fact]
    public void A_monster_winding_up_at_the_hero_is_a_fight_however_far_off()
    {
        StillWorld below = new(HeroX, HeroY, new UnderworldWorldGenerator(new ProceduralWorldGenerator(1337UL)));
        below.Entities.Clear();
        below.Entities.Add(Shooter(below.LocalPlayerInterpolatedPosition + new Vector2(20f * Tile, 0f),
            below.LocalPlayerInterpolatedPosition, AttackPhase.Windup));
        DreadWatch watch = new(below, below, below, below, 3u);

        for (int i = 0; i < 600; i++)
        {
            watch.Advance(Vector2.Zero, 0.1f);
        }

        watch.Current.Level.Should().Be(0f, "the dread is held in a fight");
    }

    [Fact]
    public void A_link_that_is_down_ends_the_dread()
    {
        StillWorld below = new(HeroX, HeroY, new UnderworldWorldGenerator(new ProceduralWorldGenerator(1337UL)));
        below.Entities.Clear();
        DreadWatch watch = new(below, below, below, below, 3u);
        for (int i = 0; i < 600; i++)
        {
            watch.Advance(Vector2.Zero, 0.1f);
        }

        watch.Current.Level.Should().BeGreaterThan(0f);
        below.LinkState = SessionLinkState.Reconnecting;
        watch.Advance(Vector2.Zero, 0.1f);

        watch.Current.Should().Be(default(Carbon.App.Abstractions.World.Exploration.Dread));
        watch.View.Should().Be(default(DreadView));
    }

    [Fact]
    public void Reduced_motion_draws_nothing_that_passes_or_stirs()
    {
        using GeometryCapture capture = new();
        ImpactFeelOptions feel = new(ReduceMotion: true);
        WorldFrame frame = Frame(Underworld(), feel);
        int floor = capture.Draw(batch => DreadPainter.DrawGround(in frame, batch, default)).Count;
        DreadView shape = Running(SignKind.Shape, 1f);

        capture.Draw(batch => DreadPainter.DrawGround(in frame, batch, in shape)).Count.Should().Be(floor);
        Ring(capture, feel).Should().BeEmpty("the ring is only heard");
        Reflection(capture, feel).Should().BeEmpty("the reflection is only heard");
    }

    [Fact]
    public void Without_the_settings_the_ring_and_the_reflection_are_drawn()
    {
        using GeometryCapture capture = new();

        Ring(capture, ImpactFeelOptions.Default).Should().NotBeEmpty();
        Reflection(capture, ImpactFeelOptions.Default).Should().NotBeEmpty();
    }

    [Fact]
    public void With_both_reduce_settings_no_sign_flickers_or_passes()
    {
        using GeometryCapture capture = new();
        ImpactFeelOptions feel = new(ReduceMotion: true, ReduceFlashes: true);
        WorldFrame frame = Frame(Underworld(), feel);
        int floor = capture.Draw(batch => DreadPainter.DrawGround(in frame, batch, default)).Count;
        PlayerLightProfile light = new(130f, new ColorRgba(255, 206, 150), 0.6f, false, false);
        PointLight glow = new(s_hero + new Vector2(Tile, 0f), 90f, new ColorRgba(90, 220, 200), 0.8f);

        foreach (SignKind kind in Enum.GetValues<SignKind>())
        {
            DreadView dread = Running(kind, 0.9f);
            List<PointLight> lights = [glow];

            DreadPainter.DimLights(lights, in dread, Tile, feel);

            lights[0].Should().Be(glow, $"{kind} puts nothing out");
            DreadPainter.Carried(in light, in dread, feel).Should().Be(light, $"{kind} sinks no light");
            capture.Draw(batch => DreadPainter.DrawGround(in frame, batch, in dread)).Count.Should().Be(floor, $"{kind} passes nothing");
        }

        Ring(capture, feel).Should().BeEmpty();
        Reflection(capture, feel).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Either_reduce_setting_leaves_the_glows_alone_and_the_eyes_to_a_short_fade(bool motion, bool flashes)
    {
        using GeometryCapture capture = new();
        ImpactFeelOptions feel = new(ReduceMotion: motion, ReduceFlashes: flashes);
        PointLight glow = new(s_hero + new Vector2(Tile, 0f), 90f, new ColorRgba(90, 220, 200), 0.8f);
        List<PointLight> lights = [glow];
        DreadView dark = Running(SignKind.GlowcapsDark, 2f);

        DreadPainter.DimLights(lights, in dark, Tile, feel);

        lights[0].Should().Be(glow);
        Sign early = Running(SignKind.Eyes, 0.1f).Sign;
        Sign soon = Running(SignKind.Eyes, 0.4f).Sign;
        Sign late = Running(SignKind.Eyes, 3f).Sign;
        VertexColor[] settled = [.. capture.Draw(batch => EyesSign.Draw(batch, in late, 2f, still: true, 1f))];
        capture.Draw(batch => EyesSign.Draw(batch, in soon, 2f, still: true, 1f)).Should().Equal(settled, "the fade is short");
        capture.Draw(batch => EyesSign.Draw(batch, in early, 2f, still: true, 1f)).Should().NotBeEmpty().And.NotEqual(settled, "they do not pop");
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
        (WorldFrame crystal, DreadView reflection, FigureViews views) = Geode(ImpactFeelOptions.Default);
        VertexColor[] shown = [.. capture.Draw(batch => DreadPainter.DrawInCrystals(in crystal, batch, in reflection, echo, in views, s_art))];
        shown.Should().NotBeEmpty("the measured frames draw it");
        capture.Batch.Begin();

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 600, i =>
        {
            DreadView dread = running[i % running.Length];
            ground.Take(world, others, s_hero);
            _ = ground.IsClear(HeroX + (i % 7), HeroY);
            DreadPainter.DrawGround(in frame, capture.Batch, in dread);
            echo.Note(s_hero + new Vector2(i % 5, 0f), Vector2.UnitX, moving: true, 0.05f);
            DreadPainter.DrawInCrystals(in crystal, capture.Batch, in reflection, echo, in views, s_art);
            DreadPainter.DimLights(lights, in dread, Tile, ImpactFeelOptions.Default);
            _ = DreadPainter.Carried(in light, in dread, ImpactFeelOptions.Default);
            capture.Batch.End();
            DreadPainter.DrawGlints(in frame, capture.Batch, in dread);
            capture.Batch.Begin();
        });

        window.Bytes.Should().Be(0, $"signs are drawn every frame ({window})");
    }

    [Fact]
    public void A_creature_that_lies_hidden_near_the_hero_is_heard_from_where_it_is()
    {
        StillWorld below = new(HeroX, HeroY, new UnderworldWorldGenerator(new ProceduralWorldGenerator(1337UL)));
        below.Entities.Clear();
        DreadWatch watch = new(below, below, below, below, 3u);
        Vector2 at = below.LocalPlayerInterpolatedPosition + new Vector2(6f * Tile, 0f);
        RemoteEntityView stalker = new(5UL, EntityKind.Monster, "gloam_stalker", at, Vector2.Zero, 8f, 30f, 30f);

        below.Entities.Add(stalker);
        watch.Advance(Vector2.Zero, 0.1f);
        watch.View.Creature.Should().BeNull("one that is seen makes no hidden sound");

        below.Entities[0] = stalker with { VisualEffects = ActorVisualEffectMask.Hidden };
        watch.Advance(Vector2.Zero, 0.1f);
        watch.View.Creature.Should().Be(at);
    }

    [Fact]
    public void The_watch_over_a_hero_under_the_ground_allocates_nothing_and_stays_quiet_above_it()
    {
        StillWorld surface = new();
        DreadWatch above = new(surface, surface, surface, surface, 3u);
        above.Advance(Vector2.Zero, 0.05f);
        above.View.Should().Be(default(DreadView));

        StillWorld below = new(HeroX, HeroY, new UnderworldWorldGenerator(new ProceduralWorldGenerator(1337UL)));
        below.Entities.Clear();
        DreadWatch watch = new(below, below, below, below, 3u);

        AllocationResult window = AllocationProbe.Measure(2000, warmupIterations: 2000, _ => watch.Advance(Vector2.Zero, 0.1f));

        window.Bytes.Should().Be(0, $"the dread is watched every frame ({window})");
        watch.View.Below.Should().BeTrue();
        watch.View.Level.Should().BeGreaterThan(0f);
        watch.Current.Level.Should().Be(watch.View.Level, "there is one dread");
    }

    private static RemoteEntityView Shooter(Vector2 from, Vector2 at, AttackPhase phase) =>
        new RemoteEntityView(9UL, EntityKind.Monster, "slime", from, Vector2.Zero, 8f, 30f, 30f) with
        {
            Attack = new AttackPhaseView(AttackKind.Projectile, phase, 0.5f, at, Vector2.Normalize(at - from), 24f, 0f, AttackAreaShape.Circle),
        };

    // The ring on the lake, and only what it adds to the floor.
    private static VertexColor[] Ring(GeometryCapture capture, ImpactFeelOptions feel)
    {
        ChunkWorld2D world = Underworld();
        Vector2 lake = new(-70f * Tile, 34f * Tile);
        world.UpdateAroundPosition(lake, chunkRadius: 3, evictionRadius: 5);
        WorldFrame frame = Frame(world, feel) with { View = Around(lake) };
        DreadView ring = new(true, 1f, new Sign(SignKind.Ripple, Shore(world, -70, 34), Vector2.UnitX, 1.5f, 8f, 2u), false);
        int floor = capture.Draw(batch => DreadPainter.DrawGround(in frame, batch, default)).Count;
        return [.. capture.Draw(batch => DreadPainter.DrawGround(in frame, batch, in ring)).Skip(floor)];
    }

    // The reflection in the geode of the Crystal Forest, with the shipped art.
    private static VertexColor[] Reflection(GeometryCapture capture, ImpactFeelOptions feel)
    {
        (WorldFrame frame, DreadView dread, FigureViews views) = Geode(feel);
        return [.. capture.Draw(batch => DreadPainter.DrawInCrystals(in frame, batch, in dread, new HeroEcho(), in views, s_art))];
    }

    private static (WorldFrame Frame, DreadView Dread, FigureViews Views) Geode(ImpactFeelOptions feel)
    {
        Vector2 at = new(337.4f * Tile, -48.5f * Tile);
        ChunkWorld2D world = Underworld();
        world.UpdateAroundPosition(at, chunkRadius: 3, evictionRadius: 5);
        StillWorld still = new();
        DreadView dread = new(true, 1f, new Sign(SignKind.LateReflection, at, Vector2.UnitX, 1.5f, 5f, 2u), false);
        return (Frame(world, feel) with { View = Around(at) }, dread, new FigureViews(still, still, still, still.Season));
    }

    private static ViewBounds Around(Vector2 middle) => new(middle.X - 320f, middle.Y - 180f, middle.X + 320f, middle.Y + 180f);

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
