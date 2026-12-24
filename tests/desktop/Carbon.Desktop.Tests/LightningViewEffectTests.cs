// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.VectorArt;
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
        Atmosphere full = Storm(reduce: false);
        Atmosphere calm = Storm(reduce: true);

        for (int i = 0; i < 1200 && full.LightningFlash < 0.5f; i++)
        {
            full.Update(Dt);
            calm.Update(Dt);
        }

        full.LightningFlash.Should().BeGreaterThan(0.5f, "the storm flashes");
        calm.FlashOverlayAlpha.Should().BeCloseTo((byte)(full.FlashOverlayAlpha * ImpactFeelOptions.ReducedFlashScale), 1);

        // The ambient reacts the frame after the flash starts.
        full.Update(Dt);
        calm.Update(Dt);
        calm.Ambient.X.Should().BeLessThan(full.Ambient.X - 0.1f);
    }

    [Fact]
    public void Feel_ReducedFlashes_ReachesTheSky()
    {
        using WorldSceneRenderer renderer = Renderer();

        renderer.Feel = new ImpactFeelOptions(ReduceFlashes: true);

        renderer.Atmosphere.ReduceFlashes.Should().BeTrue();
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
        IWorldReadModel world = Substitute.For<IWorldReadModel>();
        world.LandedStrikes.Returns((0u, Vector2.Zero));
        renderer.UpdateLightning(world, Tile, Dt);
        world.LandedStrikes.Returns((1u, Vector2.Zero));

        renderer.UpdateLightning(world, Tile, Dt);

        renderer.Impact.Trauma.Should().BeApproximately(trauma, 1e-4f);
        renderer.Atmosphere.StrikeBoost.Should().BeApproximately(boost, 1e-4f);
    }

    [Fact]
    public void SceneAmbient_CarriesTheBiomeTintAndTheStrike()
    {
        Atmosphere atmosphere = new(12f, 1440f, forcedRain: false);
        atmosphere.Update(0f);
        atmosphere.AmbientTint = new Vector3(0.9f, 1f, 1f);
        atmosphere.StrikeBoost = 0.35f;

        atmosphere.SceneAmbient.Should().Be(atmosphere.Ambient * new Vector3(0.9f, 1f, 1f) * 1.35f);
    }

    private static Atmosphere Storm(bool reduce)
    {
        Atmosphere atmosphere = new(23f, 1440f, forcedRain: null) { ReduceFlashes = reduce };
        atmosphere.SyncWeather(WeatherKind.Thunder, 0.8f);
        return atmosphere;
    }

    private static WorldSceneRenderer Renderer() =>
        new(Substitute.For<IGraphicsDevice>(), new DesktopOptions(), Substitute.For<IVectorArtLibrary>());
}
