// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Elements.Notices;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Composition;
using Carbon.Desktop.Rendering.Overlays.Plates;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Graphics.Batching.Common;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class LunarAtmosphereTests
{
    [Fact]
    public void Atmosphere_NewMoonMidnight_IsSignificantlyDarkerThanFullMoon()
    {
        WorldSky fullMoon = new(0f, 600f, forcedRain: false);
        fullMoon.Advance(new ServerSky(0f, WeatherKind.Clear, 0f, MoonPhase.FullMoon, NightEventKind.None, NightEventPhase.None), 1f / 60f, 1f);

        WorldSky newMoon = new(0f, 600f, forcedRain: false);
        newMoon.Advance(new ServerSky(0f, WeatherKind.Clear, 0f, MoonPhase.NewMoon, NightEventKind.None, NightEventPhase.None), 1f / 60f, 1f);

        float fullLum = (fullMoon.Scene.Light.Ambient.X * 0.3f) + (fullMoon.Scene.Light.Ambient.Y * 0.55f) + (fullMoon.Scene.Light.Ambient.Z * 0.15f);
        float newLum = (newMoon.Scene.Light.Ambient.X * 0.3f) + (newMoon.Scene.Light.Ambient.Y * 0.55f) + (newMoon.Scene.Light.Ambient.Z * 0.15f);

        newLum.Should().BeLessThan(fullLum * 0.35f, "a moonless night is much darker than a clear full moon");
        newMoon.Scene.Light.Darkness.Should().BeGreaterThan(0.95f);
        fullMoon.Scene.Light.Darkness.Should().BeLessThan(0.4f);
    }

    [Fact]
    public void Atmosphere_AcrossWholeDay_TransitionsSmoothlyWithoutSuddenJumps()
    {
        WorldSky atmosphere = new(0f, 600f, forcedRain: false);
        atmosphere.Advance(new ServerSky(0f, WeatherKind.Clear, 0f, MoonPhase.FirstQuarter, NightEventKind.None, NightEventPhase.None), 0f, 1f);
        Vector3 previous = atmosphere.Scene.Light.Ambient;

        for (float hour = 0.1f; hour <= 24f; hour += 0.1f)
        {
            atmosphere.Advance(new ServerSky(hour, WeatherKind.Clear, 0f, MoonPhase.FirstQuarter, NightEventKind.None, NightEventPhase.None), 1f, 1f);
            float stepDelta = (atmosphere.Scene.Light.Ambient - previous).Length();
            stepDelta.Should().BeLessThan(0.08f, $"twilight transitions at {hour:F1}h should evolve smoothly");
            previous = atmosphere.Scene.Light.Ambient;
        }
    }

    [Fact]
    public void Atmosphere_SuddenEventOrMoonShift_DampsGraduallyInsteadOfFlashing()
    {
        WorldSky atmosphere = new(22f, 600f, forcedRain: false);
        atmosphere.Advance(new ServerSky(22f, WeatherKind.Clear, 0f, MoonPhase.FullMoon, NightEventKind.None, NightEventPhase.None), 1f / 60f, 1f);
        Vector3 initialAmbient = atmosphere.Scene.Light.Ambient;

        // Sudden Blood Moon activation only moves slightly in 1 frame (smooth damping).
        atmosphere.Advance(new ServerSky(22f, WeatherKind.Clear, 0f, MoonPhase.FullMoon, NightEventKind.BloodMoon, NightEventPhase.Active), 1f / 60f, 1f);
        float oneFrameMove = (atmosphere.Scene.Light.Ambient - initialAmbient).Length();
        oneFrameMove.Should().BeLessThan(0.05f, "visual changes should ease smoothly across frames");

        for (int i = 0; i < 180; i++)
        {
            atmosphere.Advance(new ServerSky(22f, WeatherKind.Clear, 0f, MoonPhase.FullMoon, NightEventKind.BloodMoon, NightEventPhase.Active), 1f / 30f, 1f);
        }

        atmosphere.Scene.Light.BloodMoon.Should().BeGreaterThan(0.95f);
        atmosphere.Scene.Light.Ambient.X.Should().BeGreaterThan(atmosphere.Scene.Light.Ambient.Z, "Blood Moon shifts midnight ambient crimson");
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
        PlateNight.Shows(in passiveFar, distSq, 0f, ReadOnlySpan<PointLight>.Empty).Should().BeTrue();

        // Hidden at peak night darkness without lights.
        PlateNight.Shows(in passiveFar, distSq, 1f, ReadOnlySpan<PointLight>.Empty).Should().BeFalse();

        // Revealed when standing near a dynamic point light (e.g. campfire).
        PointLight[] lights = [new PointLight(new Vector2(280f, 0f), 150f, new ColorRgba(255, 180, 90), 0.9f)];
        PlateNight.Shows(in passiveFar, distSq, 1f, lights).Should().BeTrue();

        // Always revealed if damaged or actively attacking.
        RemoteEntityView injuredFar = passiveFar with { CurrentHealth = 80f };
        PlateNight.Shows(in injuredFar, distSq, 1f, ReadOnlySpan<PointLight>.Empty).Should().BeTrue();
    }

    [Fact]
    public void WorldEventBanner_ShowsOnBloodMoonWarningActiveAndDawnEnd()
    {
        HudLists.Of(c => c.MainHud).Should().Contain(typeof(WorldEventBannerElement));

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
