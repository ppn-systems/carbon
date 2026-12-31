// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Atmospherics.Weather;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Composition;
using Carbon.Desktop.Rendering.World.Structures.Lighting;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Rain and snow fall on the world, the night belongs to the hour, and the sky shows what the server said last.</summary>
public sealed class WeatherPictureTests
{
    private const float TileSize = 32f;

    [Fact]
    public void Gloom_RainAtNoon_LightsNoLamp_AndThunderDoesWithoutTheSoundsOfTheNight()
    {
        WorldSky rain = At(12f, WeatherKind.Rain, 0.7f);
        WorldSky thunder = At(12f, WeatherKind.Thunder, 1f);

        rain.Scene.Gloom.Should().BeLessThan(0.02f);
        thunder.Scene.Gloom.Should().BeGreaterThanOrEqualTo(0.02f);
        thunder.Scene.Light.Night.Should().BeLessThanOrEqualTo(0.5f, "the sounds of the night start above 0.5");
    }

    [Theory]
    [InlineData(19.2f, false, false)]
    [InlineData(23f, false, false)]
    [InlineData(23f, true, false)]
    [InlineData(23f, false, true)]
    public void Night_UnderRain_IsTheNightOfTheHour(float hour, bool bloodMoon, bool nightVision)
    {
        WorldSky clear = At(hour, WeatherKind.Clear, 0f, bloodMoon, nightVision);
        WorldSky rain = At(hour, WeatherKind.Rain, 0.7f, bloodMoon, nightVision);

        rain.Scene.Light.Night.Should().BeApproximately(clear.Scene.Light.Night, 1e-4f);
    }

    [Fact]
    public void NullFromTheSession_KeepsTheSkyOfTheFrameBefore()
    {
        WorldSky atmosphere = At(12f, WeatherKind.Thunder, 0.7f);
        float gloom = atmosphere.Scene.Gloom;
        atmosphere.Report.Hear(new ServerSky(Weather: null, RainIntensity: null));
        atmosphere.Update(0f);
        for (int frame = 0; frame < 600; frame++)
        {
            atmosphere.Update(1f / 600f);
        }

        atmosphere.Scene.Gloom.Should().BeApproximately(gloom, 0.01f, "the storm is still overhead");
        atmosphere.Report.Hear(new ServerSky(Moon: MoonPhase.NewMoon, NightEvent: NightEventKind.BloodMoon, NightEventPhase: NightEventPhase.Active));
        atmosphere.Update(0f);

        atmosphere.Report.Hear(new ServerSky(Weather: null, RainIntensity: null));
        atmosphere.Report.Hear(new ServerSky(Moon: null));
        for (int frame = 0; frame < 600; frame++)
        {
            atmosphere.Update(1f / 60f);
        }

        atmosphere.Scene.Light.Rain.Should().BeApproximately(0.7f, 1e-3f);
        atmosphere.Report.Moon.Should().Be(MoonPhase.NewMoon);
        atmosphere.Report.NightEvent.Should().Be(NightEventKind.BloodMoon);
    }

    [Fact]
    public void BeforeTheServerSpeaks_TheSkyIsClear_AndAForcedRainIsTheServersRain()
    {
        WorldSky quiet = new(12f, 1440f, forcedRain: null);
        for (int frame = 0; frame < 3600; frame++)
        {
            quiet.Update(1f);
        }

        WorldSky forced = new(12f, 1440f, forcedRain: true);
        forced.Update(0f);

        quiet.Scene.Light.Rain.Should().Be(0f);
        forced.Scene.Light.Rain.Should().BeApproximately(0.7f, 1e-6f);
    }

    [Fact]
    public void Streak_LiesAlongItsOwnMotion_AndStaysInTheWorldWhenTheViewMoves()
    {
        RainField rain = new();
        rain.Advance(0.5f, 1.5f, straight: false);
        RectangleF window = new(0f, 0f, 2000f, 2000f);
        RectangleF moved = new(40f, 0f, 2000f, 2000f);
        Vector2 before = rain.HeadOf(4, in window);
        Vector2 aside = rain.HeadOf(4, in moved);
        rain.Advance(0.001f, 1.5f, straight: false);
        Vector2 after = rain.HeadOf(4, in window);

        Vector2.Dot(Vector2.Normalize(after - before), rain.Axis).Should().BeGreaterThan(0.999f);
        rain.Axis.X.Should().BeGreaterThan(0f, "the wind tilts the rain");
        for (int i = 0; i < RainField.Streaks; i++)
        {
            Vector2 head = rain.HeadOf(i, in window);
            if (head.X >= moved.X)
            {
                Vector2.Distance(head, rain.HeadOf(i, in moved)).Should().BeLessThan(0.01f);
            }
        }

        aside.Should().NotBe(default(Vector2));
    }

    [Fact]
    public void Splashes_StayInTheWorldWhenTheViewMoves()
    {
        RectangleF window = new(0f, 0f, 800f, 600f);
        RectangleF moved = new(40f, 0f, 800f, 600f);
        RainSplashes splashes = new();
        for (int i = 0; i < RainSplashes.Places; i++)
        {
            (Vector2 at, float age) = splashes.PlaceOf(i, 3.2f, in window);
            (Vector2 other, float otherAge) = splashes.PlaceOf(i, 3.2f, in moved);
            otherAge.Should().Be(age);
            if (at.X >= moved.X)
            {
                Vector2.Distance(at, other).Should().BeLessThan(0.01f);
            }
        }
    }

    [Fact]
    public void Weather_WhileTheZoomChanges_MovesNoDropByMoreThanItsFall()
    {
        const float Frame = 1f / 60f;
        const float RainReach = (620f * Frame) + 0.1f;
        const float SnowReach = 2f;
        RainField rain = new();
        SnowField snow = new();
        RainSplashes splashes = new();
        Vector2[] drops = new Vector2[RainField.Streaks];
        Vector2[] flakes = new Vector2[SnowField.Flakes];
        (Vector2 At, float Age)[] places = new (Vector2, float)[RainSplashes.Places];
        RectangleF before = default;
        int held = 0;

        for (int frame = 0; frame < 240; frame++)
        {
            float grown = 40f * MathF.Sin(frame * 0.4f);
            RectangleF view = new(1000f - grown, 500f - grown, 800f + (2f * grown), 450f + (2f * grown));
            rain.Advance(Frame, 1.3f, straight: false);
            for (int i = 0; i < drops.Length; i++)
            {
                Vector2 now = rain.HeadOf(i, in view);
                if (frame > 0 && Inside(drops[i], before) && Inside(drops[i] + (rain.Axis * RainReach), view) && Inside(drops[i], view))
                {
                    Vector2.Distance(now, drops[i]).Should().BeLessThanOrEqualTo(RainReach, $"streak {i} in frame {frame}");
                    held++;
                }

                drops[i] = now;
            }

            for (int i = 0; i < flakes.Length; i++)
            {
                Vector2 now = snow.PositionOf(i, frame * Frame, straight: false, in view);
                if (frame > 0 && Inside(flakes[i], Shrunk(before, 10f)) && Inside(flakes[i], Shrunk(view, 10f)))
                {
                    Vector2.Distance(now, flakes[i]).Should().BeLessThanOrEqualTo(SnowReach, $"flake {i} in frame {frame}");
                    held++;
                }

                flakes[i] = now;
            }

            for (int i = 0; i < places.Length; i++)
            {
                (Vector2 At, float Age) now = splashes.PlaceOf(i, frame * Frame, in view);
                if (frame > 0 && now.Age > places[i].Age)
                {
                    now.At.Should().Be(places[i].At, "a splash holds its place for its turn");
                    held++;
                }

                places[i] = now;
            }

            before = view;
        }

        held.Should().BeGreaterThan(50_000);

        static bool Inside(Vector2 at, RectangleF box) =>
            at.X > box.X && at.X < box.X + box.Width && at.Y > box.Y && at.Y < box.Y + box.Height;

        static RectangleF Shrunk(RectangleF box, float by) => new(box.X + by, box.Y + by, box.Width - (2f * by), box.Height - (2f * by));
    }

    [Fact]
    public void Splashes_NoneOnARoofedTile()
    {
        ChunkWorld2D world = World(Vector2.Zero);
        for (int i = 2; i <= 8; i++)
        {
            world.Buildings.ForcePlaceStructure(i, 2, StructureKind.WoodWall);
            world.Buildings.ForcePlaceStructure(i, 8, StructureKind.WoodWall);
            world.Buildings.ForcePlaceStructure(2, i, StructureKind.WoodWall);
            world.Buildings.ForcePlaceStructure(8, i, StructureKind.WoodWall);
        }

        world.Buildings.Roofs.IsRoofedAt(5, 5).Should().BeTrue();
        RectangleF room = new(3f * TileSize, 3f * TileSize, 4f * TileSize, 4f * TileSize);
        using GeometryCapture capture = new();

        for (float time = 0f; time < 2f; time += 0.05f)
        {
            float now = time;
            capture.Draw(b => new RainSplashes().Draw(b, world, in room, 1f, now)).Should().BeEmpty();
        }
    }

    [Fact]
    public void Splashes_RingsOnWaterOnly()
    {
        (int x, int y) = TileOf(BiomeKind.ShallowWater);
        ChunkWorld2D world = World(new Vector2(x * TileSize, y * TileSize));
        RectangleF pond = new((x * TileSize) + 4f, (y * TileSize) + 4f, 20f, 20f);
        RectangleF land = new(0f, 0f, 20f, 20f);
        using GeometryCapture capture = new();

        // A ring lives 450 ms and has four runs; a drop on land lives 200 ms and has three cells.
        IReadOnlyList<VertexColor> onWater = capture.Draw(b => new RainSplashes().Draw(b, world, in pond, 1f / RainSplashes.Places, 0.3f));
        IReadOnlyList<VertexColor> onLand = capture.Draw(b => new RainSplashes().Draw(b, World(Vector2.Zero), in land, 1f / RainSplashes.Places, 0.1f));

        (onWater.Count % 16).Should().Be(0);
        onWater.Should().NotBeEmpty();
        (onLand.Count % 12).Should().Be(0);
    }

    [Fact]
    public void Snow_FallsOnlyInTheTwoSnowBiomes()
    {
        Enum.GetValues<BiomeKind>().Where(SnowLand.Is)
            .Should().BeEquivalentTo([BiomeKind.FrozenTundra, BiomeKind.AlpinePeaks]);
        (int x, int y) = TileOf(BiomeKind.FrozenTundra);
        Vector2 tundra = new(x * TileSize, y * TileSize);
        Precipitation snow = new();
        Precipitation rain = new();
        ChunkWorld2D frozen = World(tundra);
        ChunkWorld2D mild = World(Vector2.Zero);

        for (int frame = 0; frame < 180; frame++)
        {
            snow.AdvanceTo((frame + 1) / 60f, frozen, tundra);
            rain.AdvanceTo((frame + 1) / 60f, mild, Vector2.Zero);
        }

        snow.SnowShare.Should().Be(1f);
        rain.SnowShare.Should().Be(0f);
    }

    [Theory]
    [InlineData(RainField.Streaks)]
    [InlineData(RainField.LowStreaks)]
    public void Rain_NeverPassesItsCount(int limit)
    {
        using GeometryCapture capture = new();
        RainField rain = new();
        RectangleF view = new(0f, 0f, 1200f, 700f);

        IReadOnlyList<VertexColor> vertices = capture.Draw(b => rain.Draw(b, in view, 3f, new WindField(1f, 0f), bands: false, limit));
        IReadOnlyList<VertexColor> snow = capture.Draw(b => new SnowField().Draw(b, in view, 3f, 1f, false, limit));

        vertices.Count.Should().Be(limit * 4);
        snow.Count.Should().Be(limit * 4);
    }

    [Fact]
    public void RainAtNight_WithManyFires_AllocatesNothing()
    {
        ChunkWorld2D world = World(Vector2.Zero);
        world.Buildings.ForcePlaceStructure(12, 2, StructureKind.RoofPillar);
        for (int i = 0; i < 40; i++)
        {
            world.Buildings.ForcePlaceStructure(i % 10, i / 10, (i % 2) == 0 ? StructureKind.Campfire : StructureKind.StandingTorch);
        }

        WorldSky atmosphere = At(23f, WeatherKind.Rain, 0.7f);
        StationFires fires = new();
        PillarLampRenderer lamps = new();
        RainSplashes splashes = new();
        SnowField snow = new();
        RectangleF view = new(-100f, -100f, 640f, 360f);
        using GeometryCapture capture = new();
        List<PointLight> lights = new(256);
        GeometryBatch batch = capture.Batch;

        void Frame(int i)
        {
            atmosphere.Update(1f / 60f);
            lights.Clear();
            for (int light = 0; light < 128; light++)
            {
                lights.Add(new PointLight(new Vector2(light, light), 50f, new ColorRgba(255, 255, 255), 0.5f));
            }

            batch.Begin();
            SkyShadows.Draw(batch, atmosphere.Overhead.Birds, atmosphere.Frame(rich: true), 32f, new ViewBounds(-100f, -100f, 540f, 260f));
            FireScene scene = new(i / 60f, 1.5f, atmosphere.Scene.Light.Rain, true, false, false, true, Wind: default);
            splashes.Draw(batch, world, in view, atmosphere.Scene.Light.Rain, i / 60f);
            fires.Draw(batch, world, lights, in view, in scene);
            lamps.Draw(batch, world, WorldKind.TownHub, lights, in view, in scene, atmosphere.Scene.Gloom, rich: true);
            lamps.Glass.Draw(batch, Matrix4x4.Identity, 640, 360, default, []);
            atmosphere.Overhead.Draw(batch, atmosphere.Frame(rich: true), new ViewBounds(-100f, -100f, 540f, 260f));
            snow.Draw(batch, in view, atmosphere.Scene.Light.Rain, i / 60f, false, SnowField.Flakes);
            batch.End();
        }

        AllocationResult result = AllocationProbe.Measure(600, warmupIterations: 600, Frame);

        result.Bytes.Should().Be(0, result.ToString());
    }

    private static ChunkWorld2D World(Vector2 around)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), tileSize: TileSize);
        world.UpdateAroundPosition(around, chunkRadius: 1, evictionRadius: 2);
        return world;
    }

    private static (int X, int Y) TileOf(BiomeKind biome)
    {
        ProceduralWorldGenerator generator = new(1337UL);
        for (int ring = 0; ring < 100; ring++)
        {
            for (int i = -ring; i <= ring; i++)
            {
                foreach ((int x, int y) in new[] { (i * 16, -ring * 16), (i * 16, ring * 16), (-ring * 16, i * 16), (ring * 16, i * 16) })
                {
                    if (generator.SampleTile(x, y).Biome == biome && generator.SampleTile(x + 1, y + 1).Biome == biome)
                    {
                        return (x, y);
                    }
                }
            }
        }

        throw new InvalidOperationException($"no {biome} near the origin");
    }

    private static WorldSky At(float hour, WeatherKind weather, float rain, bool bloodMoon = false, bool nightVision = false)
    {
        WorldSky atmosphere = new(hour, 1440f, forcedRain: null);
        atmosphere.Scene.NightVisionActive = nightVision;
        atmosphere.Report.Hear(new ServerSky(Weather: weather, RainIntensity: rain));
        atmosphere.Report.Hear(new ServerSky(Moon: MoonPhase.FullMoon,
            NightEvent: bloodMoon ? NightEventKind.BloodMoon : NightEventKind.None,
            NightEventPhase: bloodMoon ? NightEventPhase.Active : NightEventPhase.None));
        atmosphere.Update(0f);
        return atmosphere;
    }
}
