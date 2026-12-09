// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Desktop.Rendering.World;
using Carbon.Graphics.Batching.Common;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Hud.Banners;

namespace Carbon.Desktop.Tests;

public sealed class LunarAtmosphereTests
{
    [Fact]
    public void Atmosphere_NewMoonMidnight_IsSignificantlyDarkerThanFullMoon()
    {
        Atmosphere fullMoon = new(0f, 600f, forcedRain: false);
        WorldSceneRenderer.AdvanceAtmosphere(fullMoon, 0f, WeatherKind.Clear, 0f, MoonPhase.FullMoon, NightEventKind.None, NightEventPhase.None, 1f / 60f, 1f);

        Atmosphere newMoon = new(0f, 600f, forcedRain: false);
        WorldSceneRenderer.AdvanceAtmosphere(newMoon, 0f, WeatherKind.Clear, 0f, MoonPhase.NewMoon, NightEventKind.None, NightEventPhase.None, 1f / 60f, 1f);

        float fullLum = (fullMoon.Ambient.X * 0.3f) + (fullMoon.Ambient.Y * 0.55f) + (fullMoon.Ambient.Z * 0.15f);
        float newLum = (newMoon.Ambient.X * 0.3f) + (newMoon.Ambient.Y * 0.55f) + (newMoon.Ambient.Z * 0.15f);

        newLum.Should().BeLessThan(fullLum * 0.35f, "a moonless night is much darker than a clear full moon");
        newMoon.DarknessFactor.Should().BeGreaterThan(0.95f);
        fullMoon.DarknessFactor.Should().BeLessThan(0.4f);
    }

    [Fact]
    public void Atmosphere_AcrossWholeDay_TransitionsSmoothlyWithoutSuddenJumps()
    {
        Atmosphere atmosphere = new(0f, 600f, forcedRain: false);
        WorldSceneRenderer.AdvanceAtmosphere(atmosphere, 0f, WeatherKind.Clear, 0f, MoonPhase.FirstQuarter, NightEventKind.None, NightEventPhase.None, 0f, 1f);
        Vector3 previous = atmosphere.Ambient;

        for (float hour = 0.1f; hour <= 24f; hour += 0.1f)
        {
            WorldSceneRenderer.AdvanceAtmosphere(atmosphere, hour, WeatherKind.Clear, 0f, MoonPhase.FirstQuarter, NightEventKind.None, NightEventPhase.None, 1f, 1f);
            float stepDelta = (atmosphere.Ambient - previous).Length();
            stepDelta.Should().BeLessThan(0.08f, $"twilight transitions at {hour:F1}h should evolve smoothly");
            previous = atmosphere.Ambient;
        }
    }

    [Fact]
    public void Atmosphere_SuddenEventOrMoonShift_DampsGraduallyInsteadOfFlashing()
    {
        Atmosphere atmosphere = new(22f, 600f, forcedRain: false);
        WorldSceneRenderer.AdvanceAtmosphere(atmosphere, 22f, WeatherKind.Clear, 0f, MoonPhase.FullMoon, NightEventKind.None, NightEventPhase.None, 1f / 60f, 1f);
        Vector3 initialAmbient = atmosphere.Ambient;

        // Sudden Blood Moon activation only moves slightly in 1 frame (smooth damping).
        WorldSceneRenderer.AdvanceAtmosphere(atmosphere, 22f, WeatherKind.Clear, 0f, MoonPhase.FullMoon, NightEventKind.BloodMoon, NightEventPhase.Active, 1f / 60f, 1f);
        float oneFrameMove = (atmosphere.Ambient - initialAmbient).Length();
        oneFrameMove.Should().BeLessThan(0.05f, "visual changes should ease smoothly across frames");

        for (int i = 0; i < 180; i++)
        {
            WorldSceneRenderer.AdvanceAtmosphere(atmosphere, 22f, WeatherKind.Clear, 0f, MoonPhase.FullMoon, NightEventKind.BloodMoon, NightEventPhase.Active, 1f / 30f, 1f);
        }

        atmosphere.BloodMoonStrength.Should().BeGreaterThan(0.95f);
        atmosphere.Ambient.X.Should().BeGreaterThan(atmosphere.Ambient.Z, "Blood Moon shifts midnight ambient crimson");
    }

    [Fact]
    public void TimeOfDayGrading_BloodMoonAndZeroAlloc_SampleCleanly()
    {
        ColorGrade bloodGrade = TimeOfDayGrading.Sample(23f, 0f, moonIllumination: 0.75f, bloodMoon: 1f, bloodWarning: 0f);
        bloodGrade.Gain.X.Should().BeGreaterThan(bloodGrade.Gain.Z, "Blood Moon boosts red over blue highlights");

        AllocationResult alloc = AllocationProbe.Measure(
            2000,
            warmupIterations: 2000,
            i => _ = TimeOfDayGrading.Sample(i * 0.013f, i % 10 * 0.1f, 0.5f, 0.8f, 0.2f));
        alloc.Bytes.Should().Be(0);
    }

    [Fact]
    public void ShouldShowMonsterOverlay_RespectsDarknessAndDynamicLightPools()
    {
        RemoteEntityView passiveFar = new(
            NetworkId: 1UL,
            Kind: EntityKind.Monster,
            Name: "Mob",
            Position: new Vector2(260f, 0f),
            Velocity: Vector2.Zero,
            Radius: 12f,
            CurrentHealth: 100f,
            MaxHealth: 100f,
            ArchetypeId: 1001,
            FacingDirection: Vector2.UnitX);
        float distSq = 260f * 260f;

        // Visible during full daylight.
        WorldEntityOverlayRenderer.ShouldShowMonsterOverlay(in passiveFar, distSq, 0f, ReadOnlySpan<PointLight>.Empty).Should().BeTrue();

        // Hidden at peak night darkness without lights.
        WorldEntityOverlayRenderer.ShouldShowMonsterOverlay(in passiveFar, distSq, 1f, ReadOnlySpan<PointLight>.Empty).Should().BeFalse();

        // Revealed when standing near a dynamic point light (e.g. campfire).
        PointLight[] lights = [new PointLight(new Vector2(280f, 0f), 150f, new ColorRgba(255, 180, 90), 0.9f)];
        WorldEntityOverlayRenderer.ShouldShowMonsterOverlay(in passiveFar, distSq, 1f, lights).Should().BeTrue();

        // Always revealed if damaged or actively attacking.
        RemoteEntityView injuredFar = passiveFar with { CurrentHealth = 80f };
        WorldEntityOverlayRenderer.ShouldShowMonsterOverlay(in injuredFar, distSq, 1f, ReadOnlySpan<PointLight>.Empty).Should().BeTrue();
    }

    [Fact]
    public void WorldEventBanner_ShowsOnBloodMoonWarningActiveAndDawnEnd()
    {
        HudComposition.MainHud.ToArray().Should().Contain(HudElement.WorldEventBanner);

        WorldEventBannerWidget banner = new();
        banner.Update(NightEventKind.None, NightEventPhase.None, 0.1f);
        banner.IsVisible.Should().BeFalse();

        banner.Update(NightEventKind.BloodMoon, NightEventPhase.Warning, 0.1f);
        banner.IsVisible.Should().BeTrue();

        banner.Update(NightEventKind.BloodMoon, NightEventPhase.Warning, 6.0f);
        banner.IsVisible.Should().BeFalse();

        banner.Update(NightEventKind.BloodMoon, NightEventPhase.Active, 0.1f);
        banner.IsVisible.Should().BeTrue();

        banner.Update(NightEventKind.BloodMoon, NightEventPhase.Active, 6.0f);
        banner.IsVisible.Should().BeFalse();

        banner.Update(NightEventKind.None, NightEventPhase.None, 0.1f);
        banner.IsVisible.Should().BeTrue();
    }
}
