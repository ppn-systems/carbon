// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Composition;
using Carbon.App.Rendering.Feedback;
using Carbon.App.VectorArt;
using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What lightning does to the view: the thunderstorm flash under reduced flashes, and a landed strike's light and shake.</summary>
public sealed class LightningViewEffectTests
{
    private const float Dt = 1f / 60f;
    private const float Tile = 32f;

    [Fact]
    public void ThunderFlash_ReducedFlashes_IsSoftenedInTheAmbientAndTheOverlay()
    {
        WorldSky full = Storm(reduce: false);
        WorldSky calm = Storm(reduce: true);

        for (int i = 0; i < 1200 && full.Storm.Flash < 0.5f; i++)
        {
            full.Update(Dt);
            calm.Update(Dt);
        }

        full.Storm.Flash.Should().BeGreaterThan(0.5f, "the storm flashes");
        calm.Storm.OverlayAlpha(calm.Feel).Should().BeCloseTo((byte)(full.Storm.OverlayAlpha(full.Feel) * ImpactFeelOptions.ReducedFlashScale), 1);

        // The ambient reacts the frame after the flash starts.
        full.Update(Dt);
        calm.Update(Dt);
        calm.Scene.Light.Ambient.X.Should().BeLessThan(full.Scene.Light.Ambient.X - 0.1f);
    }

    [Fact]
    public void Feel_ReducedFlashes_ReachesTheSky()
    {
        using WorldSceneRenderer renderer = Renderer();

        renderer.Feel = new ImpactFeelOptions(ReduceFlashes: true);

        renderer.Sky.Feel.ReduceFlashes.Should().BeTrue();
    }

    [Theory]
    [InlineData(0f, 0.35f, 0.35f)]
    [InlineData(6f, 0.2975f, 0.175f)]
    [InlineData(12f, 0.245f, 0f)]
    [InlineData(20f, 0.175f, 0f)]
    [InlineData(40f, 0f, 0f)]
    [InlineData(60f, 0f, 0f)]
    public void Impulse_Strike_WeakensWithDistance(float tiles, float boost, float trauma)
    {
        LightningImpulse impulse = default;
        _ = impulse.Step(Dt, 0, default, default, Tile, false);

        float shake = impulse.Step(Dt, 1, new Vector2(tiles * Tile, 0f), Vector2.Zero, Tile, false);

        impulse.Boost.Should().BeApproximately(boost, 1e-4f);
        shake.Should().BeApproximately(trauma, 1e-4f);
    }

    [Fact]
    public void Impulse_Boost_LastsOneHundredTwentyMillisecondsAndAtMostOncePerGap()
    {
        LightningImpulse impulse = default;
        _ = impulse.Step(Dt, 0, default, default, Tile, false);
        _ = impulse.Step(Dt, 1, default, default, Tile, false);

        _ = impulse.Step(0.11f, 1, default, default, Tile, false);
        impulse.Boost.Should().BePositive();
        _ = impulse.Step(0.02f, 1, default, default, Tile, false);
        impulse.Boost.Should().Be(0f);

        _ = impulse.Step(1f, 2, default, default, Tile, false);
        impulse.Boost.Should().Be(0f, "1.13 s after the last one");
        _ = impulse.Step(0.4f, 3, default, default, Tile, false);
        impulse.Boost.Should().BePositive();
    }

    [Fact]
    public void Impulse_StrikesBeforeTheViewOpened_AreIgnored()
    {
        LightningImpulse impulse = default;

        impulse.Step(Dt, 5, default, default, Tile, false).Should().Be(0f);
        impulse.Boost.Should().Be(0f);
    }

    [Theory]
    [InlineData(true, true, 0.35f, 0f)]
    [InlineData(false, false, 0f, 0.35f)]
    public void Renderer_Strike_FollowsTheSettings(bool shake, bool reduce, float trauma, float boost)
    {
        using WorldSceneRenderer renderer = Renderer();
        renderer.Feel = new ImpactFeelOptions(shake, reduce);
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.Hazards.Lightning.Landed().Returns((0u, Vector2.Zero));
        renderer.Clocks.Strikes.Advance(world, Tile, Dt, renderer.Feel);
        world.Hazards.Lightning.Landed().Returns((1u, Vector2.Zero));

        renderer.Clocks.Strikes.Advance(world, Tile, Dt, renderer.Feel);

        renderer.Impact.Trauma.Should().BeApproximately(trauma, 1e-4f);
        renderer.Sky.Scene.StrikeBoost.Should().BeApproximately(boost, 1e-4f);
    }

    [Fact]
    public void SceneAmbient_CarriesTheBiomeTintAndTheStrike()
    {
        WorldSky atmosphere = new(12f, 1440f, forcedRain: false);
        atmosphere.Update(0f);
        atmosphere.Scene.AmbientTint = new Vector3(0.9f, 1f, 1f);
        atmosphere.Scene.StrikeBoost = 0.35f;

        atmosphere.Scene.SceneAmbient.Should().Be(atmosphere.Scene.Light.Ambient * new Vector3(0.9f, 1f, 1f) * 1.35f);
    }

    private static WorldSky Storm(bool reduce)
    {
        WorldSky atmosphere = new(23f, 1440f, forcedRain: null) { Feel = new ImpactFeelOptions(ReduceFlashes: reduce) };
        atmosphere.Report.Hear(new ServerSky(Weather: WeatherKind.Thunder, RainIntensity: 0.8f));
        return atmosphere;
    }

    private static WorldSceneRenderer Renderer() =>
        new(Substitute.For<IGraphicsDevice>(), new ViewOptions(), TestMachine.Resources, Substitute.For<IVectorArtLibrary>());
}
