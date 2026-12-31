// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Composition;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Online, the server owns the hour. The sky used to be stepped with zero time then, which froze rain,
/// splashes, cloud drift and fireflies for every online player. Its animation now runs on frame time regardless.
/// </summary>
public sealed class WorldSkyClockTests : IDisposable
{
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());

    public void Dispose() => _device.Dispose();

    [Fact]
    public void Advance_ServerOwnsTheHour_StillAnimates()
    {
        WorldSky atmosphere = new(23f, 1440f, forcedRain: null);

        for (int frame = 0; frame < 60; frame++)
        {
            atmosphere.Advance(new ServerSky(Hour: 23f), frameDt: 1f / 60f, timeScale: 1f);
        }

        atmosphere.Clock.AnimationTime.Should().BeApproximately(1f, 1e-3f, "a second of frames moves rain, clouds and fireflies by a second");
        atmosphere.Clock.Hour.Should().Be(23f, "the hour stays the server's");
    }

    [Fact]
    public void Advance_ServerOwnsTheHour_FirefliesMove()
    {
        WorldSky atmosphere = new(23f, 1440f, forcedRain: false);
        atmosphere.Advance(new ServerSky(23f), 1f / 60f, 1f);
        using GeometryBatch batch = new(_device);
        ChunkWorld2D chunks = new(new ProceduralWorldGenerator(1337UL));
        Vector2 forest = new(-48f * chunks.TileSize, -6f * chunks.TileSize);
        chunks.UpdateAroundPosition(forest, chunkRadius: 2);
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.LocalPlayerInterpolatedPosition.Returns(forest);
        List<PointLight> lit = new();
        Vector2? first = null;
        Vector2? later = null;

        // Each fly flashes on its own time: three seconds of frames see the group light up and move.
        for (int frame = 0; frame < 180; frame++)
        {
            atmosphere.Advance(new ServerSky(23f), 1f / 60f, 1f);
            batch.Begin();
            atmosphere.Ground.Draw(
                batch, world, chunks, [], atmosphere.Frame(rich: true), new ViewBounds(forest.X - 600f, forest.Y - 340f, forest.X + 600f, forest.Y + 340f), new GroundUnder(world.Tower));
            batch.End();
            lit.Clear();
            atmosphere.Wilds.CollectLights(lit, atmosphere.Frame(rich: true));
            lit.RemoveAll(light => light.Radius != 20f); // the eyes in a bush are not fireflies
            if (lit.Count > 0)
            {
                first ??= lit[0].Position;
                later = lit[0].Position;
            }
        }

        first.Should().NotBeNull("fireflies come out at 23:00 in clear weather");
        later.Should().NotBe(first, "fireflies drift between frames online");
    }

    [Fact]
    public void Advance_ServerOwnsTheHour_RainFalls()
    {
        WorldSky atmosphere = new(11f, 1440f, forcedRain: true);
        RectangleF window = new(0f, 0f, 4096f, 4096f);
        atmosphere.Advance(new ServerSky(11f), 1f / 60f, 1f);
        Vector2 before = atmosphere.Overhead.Rain.HeadOf(7, in window);

        atmosphere.Advance(new ServerSky(11f), 1f / 60f, 1f);
        Vector2 after = atmosphere.Overhead.Rain.HeadOf(7, in window);

        atmosphere.Scene.Light.Rain.Should().Be(0.7f, "a forced rain is the server's rain");
        after.Y.Should().BeGreaterThan(before.Y, "a rain streak falls between two online frames");
    }

    [Fact]
    public void Advance_ServerOwnsTheHour_CloudShadeDrifts()
    {
        WorldSky atmosphere = new(11f, 1440f, forcedRain: true);
        using GeometryCapture capture = new();
        atmosphere.Advance(new ServerSky(11f), 1f / 60f, 1f);
        Vector2[] before = Shade(capture, atmosphere);

        for (int frame = 0; frame < 600; frame++)
        {
            atmosphere.Advance(new ServerSky(11f), 1f / 60f, 1f);
        }

        before.Should().NotBeEmpty("an overcast sky casts shade around the view");
        Shade(capture, atmosphere).Should().NotEqual(before, "shade drifts with the wind between online frames");
    }

    [Fact]
    public void Advance_ServerOwnsTheHour_KeepsTheWeatherWhereItWas()
    {
        WorldSky atmosphere = new(12f, 1440f, forcedRain: null);
        atmosphere.Advance(new ServerSky(12f), 1f / 60f, 1f);
        float rain = atmosphere.Scene.Light.Rain;

        for (int frame = 0; frame < 6000; frame++)
        {
            atmosphere.Advance(new ServerSky(12f), 1f / 60f, 1f);
        }

        atmosphere.Scene.Light.Rain.Should().Be(rain, "online weather is unchanged by this fix (each client would otherwise roll its own rain)");
    }

    [Fact]
    public void Advance_Offline_RunsTheDayCycleAtTheTimeScale()
    {
        WorldSky atmosphere = new(6f, 1440f, forcedRain: false);

        atmosphere.Advance(new ServerSky(), frameDt: 1f, timeScale: 60f);

        atmosphere.Clock.Hour.Should().BeApproximately(7f, 1e-3f, "60 s of a 1440 s day is one hour");
        atmosphere.Clock.AnimationTime.Should().BeApproximately(60f, 1e-3f);
    }

    [Fact]
    public void CollectPlayerLantern_NightButNotNoon_AddsAWarmLightAtThePlayer()
    {
        WorldSky night = new(23f, 1440f, forcedRain: false);
        night.Advance(new ServerSky(23f), 1f / 60f, 1f);
        WorldSky noon = new(12f, 1440f, forcedRain: false);
        noon.Advance(new ServerSky(12f), 1f / 60f, 1f);
        List<PointLight> nightLights = new();
        List<PointLight> noonLights = new();

        PlayerLightProfile passive = new(110f, new ColorRgba(255, 206, 150), 0.4f, Flicker: false, HasNightVision: false);
        HeroLantern.Collect(nightLights, new Vector2(100f, 100f), in passive, coreless: false, night.Frame(rich: true));
        HeroLantern.Collect(noonLights, new Vector2(100f, 100f), in passive, coreless: false, noon.Frame(rich: true));

        nightLights.Should().ContainSingle("the hero carries a lantern at night");
        Vector2.Distance(nightLights[0].Position, new Vector2(100f, 100f)).Should().BeLessThan(32f);
        noonLights.Should().BeEmpty("no lantern by day");
    }

    private static Vector2[] Shade(GeometryCapture capture, WorldSky atmosphere) =>
        [.. capture.Draw(batch => SkyShadows.Draw(batch, atmosphere.Overhead.Birds, atmosphere.Frame(rich: true), 32f, new ViewBounds(-1000f, -600f, 1000f, 600f))).Select(v => v.Position)];
}
