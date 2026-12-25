// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using NSubstitute;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Online, the server owns the hour. The atmosphere used to be stepped with zero time then, which froze rain,
/// splashes, cloud drift and fireflies for every online player. Its animation now runs on frame time regardless.
/// </summary>
public sealed class AtmosphereClockTests : IDisposable
{
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());

    public void Dispose() => _device.Dispose();

    [Fact]
    public void AdvanceAtmosphere_ServerOwnsTheHour_StillAnimates()
    {
        Atmosphere atmosphere = new(23f, 1440f, forcedRain: null);

        for (int frame = 0; frame < 60; frame++)
        {
            WorldSceneRenderer.AdvanceAtmosphere(atmosphere, authoritativeHour: 23f, frameDt: 1f / 60f, timeScale: 1f);
        }

        atmosphere.AnimationTime.Should().BeApproximately(1f, 1e-3f, "a second of frames moves rain, clouds and fireflies by a second");
        atmosphere.Hour.Should().Be(23f, "the hour stays the server's");
    }

    [Fact]
    public void AdvanceAtmosphere_ServerOwnsTheHour_FirefliesMove()
    {
        Atmosphere atmosphere = new(23f, 1440f, forcedRain: false);
        WorldSceneRenderer.AdvanceAtmosphere(atmosphere, 23f, 1f / 60f, 1f);
        using GeometryBatch batch = new(_device);
        ChunkWorld2D chunks = new(new ProceduralWorldGenerator(1337UL));
        Vector2 forest = new(-48f * chunks.TileSize, -6f * chunks.TileSize);
        chunks.UpdateAroundPosition(forest, chunkRadius: 2);
        IWorldReadModel world = Substitute.For<IWorldReadModel>();
        world.LocalPlayerInterpolatedPosition.Returns(forest);
        List<PointLight> lit = new();
        Vector2? first = null;
        Vector2? later = null;

        // Each fly flashes on its own time: three seconds of frames see the group light up and move.
        for (int frame = 0; frame < 180; frame++)
        {
            WorldSceneRenderer.AdvanceAtmosphere(atmosphere, 23f, 1f / 60f, 1f);
            batch.Begin();
            atmosphere.DrawGroundLife(
                batch, world, chunks, chunks.TileSize, [], rich: true, forest.X - 600f, forest.Y - 340f, forest.X + 600f, forest.Y + 340f);
            batch.End();
            lit.Clear();
            atmosphere.CollectFireflyLights(lit);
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
    public void AdvanceAtmosphere_ServerOwnsTheHour_RainFalls()
    {
        Atmosphere atmosphere = new(11f, 1440f, forcedRain: true);
        RectangleF window = new(0f, 0f, 4096f, 4096f);
        WorldSceneRenderer.AdvanceAtmosphere(atmosphere, 11f, 1f / 60f, 1f);
        Vector2 before = atmosphere.Falling.HeadOf(7, in window);

        WorldSceneRenderer.AdvanceAtmosphere(atmosphere, 11f, 1f / 60f, 1f);
        Vector2 after = atmosphere.Falling.HeadOf(7, in window);

        atmosphere.Rain.Should().Be(0.7f, "a forced rain is the server's rain");
        after.Y.Should().BeGreaterThan(before.Y, "a rain streak falls between two online frames");
    }

    [Fact]
    public void AdvanceAtmosphere_ServerOwnsTheHour_CloudShadeDrifts()
    {
        Atmosphere atmosphere = new(11f, 1440f, forcedRain: true);
        using GeometryCapture capture = new();
        WorldSceneRenderer.AdvanceAtmosphere(atmosphere, 11f, 1f / 60f, 1f);
        Vector2[] before = Shade(capture, atmosphere);

        for (int frame = 0; frame < 600; frame++)
        {
            WorldSceneRenderer.AdvanceAtmosphere(atmosphere, 11f, 1f / 60f, 1f);
        }

        before.Should().NotBeEmpty("an overcast sky casts shade around the view");
        Shade(capture, atmosphere).Should().NotEqual(before, "shade drifts with the wind between online frames");
    }

    [Fact]
    public void AdvanceAtmosphere_ServerOwnsTheHour_KeepsTheWeatherWhereItWas()
    {
        Atmosphere atmosphere = new(12f, 1440f, forcedRain: null);
        WorldSceneRenderer.AdvanceAtmosphere(atmosphere, 12f, 1f / 60f, 1f);
        float rain = atmosphere.Rain;

        for (int frame = 0; frame < 6000; frame++)
        {
            WorldSceneRenderer.AdvanceAtmosphere(atmosphere, 12f, 1f / 60f, 1f);
        }

        atmosphere.Rain.Should().Be(rain, "online weather is unchanged by this fix (each client would otherwise roll its own rain)");
    }

    [Fact]
    public void AdvanceAtmosphere_Offline_RunsTheDayCycleAtTheTimeScale()
    {
        Atmosphere atmosphere = new(6f, 1440f, forcedRain: false);

        WorldSceneRenderer.AdvanceAtmosphere(atmosphere, authoritativeHour: null, frameDt: 1f, timeScale: 60f);

        atmosphere.Hour.Should().BeApproximately(7f, 1e-3f, "60 s of a 1440 s day is one hour");
        atmosphere.AnimationTime.Should().BeApproximately(60f, 1e-3f);
    }

    [Fact]
    public void CollectPlayerLantern_NightButNotNoon_AddsAWarmLightAtThePlayer()
    {
        Atmosphere night = new(23f, 1440f, forcedRain: false);
        WorldSceneRenderer.AdvanceAtmosphere(night, 23f, 1f / 60f, 1f);
        Atmosphere noon = new(12f, 1440f, forcedRain: false);
        WorldSceneRenderer.AdvanceAtmosphere(noon, 12f, 1f / 60f, 1f);
        List<PointLight> nightLights = new();
        List<PointLight> noonLights = new();

        night.CollectPlayerLantern(nightLights, new Vector2(100f, 100f));
        noon.CollectPlayerLantern(noonLights, new Vector2(100f, 100f));

        nightLights.Should().ContainSingle("the hero carries a lantern at night");
        Vector2.Distance(nightLights[0].Position, new Vector2(100f, 100f)).Should().BeLessThan(32f);
        noonLights.Should().BeEmpty("no lantern by day");
    }

    private static Vector2[] Shade(GeometryCapture capture, Atmosphere atmosphere) =>
        [.. capture.Draw(batch => atmosphere.DrawCloudShadows(batch, -1000f, -600f, 1000f, 600f)).Select(v => v.Position)];
}
