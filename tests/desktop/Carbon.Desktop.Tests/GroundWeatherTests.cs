// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.World.Weathering;
using Carbon.Contracts.Common.Worlds;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the rain leaves on the ground, and how long it stays (prompt 304 D1, D2).</summary>
public sealed class GroundWeatherTests
{
    private const float Noon = 12f;
    private const float Night = 23f;
    private const float Rain = GroundWeather.OrdinaryRain;

    [Fact]
    public void Rain_wets_the_ground_and_the_sun_dries_it()
    {
        GroundWeather soaked = GroundWeather.Dry.After(40f, Rain, Noon, false);
        GroundWeather full = GroundWeather.Dry.After(150f, Rain, Noon, false);

        soaked.Wet.Should().Be(1f);
        soaked.Puddles.Should().BeApproximately(40f / 150f, 1e-5f);
        soaked.Snow.Should().BeApproximately(40f / 240f, 1e-5f);
        full.Puddles.Should().Be(1f);
        GroundWeather.Dry.After(240f, Rain, Noon, false).Snow.Should().Be(1f);

        full.After(60f, 0f, Noon, false).Wet.Should().BeApproximately(0.5f, 1e-5f);
        full.After(60f, 0f, Noon, false).Sand.Should().Be(0f, "sand soaks and dries in half the time");
        full.After(120f, 0f, Noon, false).Wet.Should().Be(0f);
        full.After(120f, 0f, Noon, false).Puddles.Should().BeApproximately(0.5f, 1e-5f);
        full.After(240f, 0f, Noon, false).Puddles.Should().Be(0f);
        full.After(120f, 0f, Night, true).Wet.Should().BeApproximately(0.5f, 1e-5f);
    }

    [Fact]
    public void A_storm_is_faster_in_proportion() =>
        GroundWeather.Dry.After(20f, 1f, Noon, false).Wet.Should().BeApproximately(20f * (1f / Rain) / 40f, 1e-5f);

    [Theory]
    [InlineData(Rain, Noon)]
    [InlineData(1f, Night)]
    [InlineData(0f, Noon)]
    [InlineData(0f, Night)]
    public void One_long_step_equals_many_short_ones(float rain, float hour)
    {
        GroundWeather start = rain > 0f ? GroundWeather.Dry : GroundWeather.Dry.After(200f, Rain, Noon, false);
        GroundWeather stepped = start;
        for (int i = 0; i < 3000; i++)
        {
            stepped = stepped.After(0.05f, rain, hour, hour == Night);
        }

        GroundWeather once = start.After(150f, rain, hour, hour == Night);

        stepped.Wet.Should().BeApproximately(once.Wet, 1e-3f);
        stepped.Sand.Should().BeApproximately(once.Sand, 1e-3f);
        stepped.Puddles.Should().BeApproximately(once.Puddles, 1e-3f);
        stepped.Snow.Should().BeApproximately(once.Snow, 1e-3f);
        stepped.SunOnWet.Should().BeApproximately(once.SunOnWet, 0.2f);
    }

    [Fact]
    public void The_sun_stands_on_wet_ground_only_while_it_is_wet_and_by_day()
    {
        GroundWeather wet = GroundWeather.Dry.After(40f, Rain, Noon, false);

        wet.After(30f, 0f, Noon, false).SunOnWet.Should().BeApproximately(30f, 1e-3f);
        wet.After(500f, 0f, Noon, false).SunOnWet.Should().BeApproximately(120f, 1e-3f);
        wet.After(30f, 0f, Night, true).SunOnWet.Should().Be(0f);
        wet.After(30f, 0f, Noon, false).After(1f, 0f, Night, true).SunOnWet
            .Should().Be(float.PositiveInfinity, "what the sun began does not rise through the night");
    }

    [Fact]
    public void A_late_joiner_in_rain_finds_wet_ground_and_in_the_clear_dry_ground()
    {
        WeatherMemory raining = new();
        raining.Advance(WorldKind.Overworld, Rain, 0f, Noon, false);
        WeatherMemory clear = new();
        clear.Advance(WorldKind.Overworld, 0f, 0f, Noon, false);

        raining.Now.Wet.Should().Be(1f);
        raining.Now.Puddles.Should().Be(1f);
        raining.Now.Snow.Should().Be(1f);
        clear.Now.Should().Be(GroundWeather.Dry);
    }

    [Fact]
    public void Before_the_server_speaks_of_a_world_nothing_is_guessed()
    {
        WeatherMemory memory = new();
        memory.Advance(WorldKind.Overworld, null, 5f, Noon, false);

        memory.Now.Wet.Should().Be(0f);

        memory.Advance(WorldKind.Overworld, Rain, 0f, Noon, false);

        memory.Now.Puddles.Should().Be(1f, "the first word decides");
    }

    [Fact]
    public void Who_returns_to_a_rainy_land_finds_it_wet()
    {
        WeatherMemory memory = new();
        memory.Advance(WorldKind.Overworld, 0f, 0f, Noon, false);
        memory.Advance(WorldKind.Dungeon, null, 600f, Noon, false);

        memory.Advance(WorldKind.Overworld, Rain, 0f, Noon, false);
        memory.Now.Should().Be(GroundWeather.Soaked, "it has been raining while the hero was away");

        memory.Advance(WorldKind.Dungeon, null, 30f, Noon, false);
        memory.Advance(WorldKind.Overworld, 0f, 0f, Noon, false);

        memory.Now.Wet.Should().BeApproximately(1f - (30f / 120f), 1e-5f, "a clear sky leaves what the land had");
    }

    [Fact]
    public void A_visit_to_a_cave_does_not_forget_the_rain()
    {
        WeatherMemory memory = new();
        memory.Advance(WorldKind.Overworld, Rain, 0f, Noon, false);

        // The cave's sky is clear: the land outside dries slowly while the hero is in it, and keeps what it has.
        memory.Advance(WorldKind.Dungeon, null, 0f, Noon, false);
        memory.Advance(WorldKind.Dungeon, 0f, 30f, Noon, false);
        memory.Now.Wet.Should().Be(0f);
        memory.Advance(WorldKind.Overworld, null, 0f, Noon, false);

        memory.Now.Wet.Should().BeApproximately(1f - (30f / 120f), 1e-5f);
    }

    [Fact]
    public void A_lost_connection_changes_nothing()
    {
        WeatherMemory memory = new();

        // A dry land that it starts to rain on: one already soaked could not show the puddles rising.
        memory.Advance(WorldKind.Overworld, 0f, 0f, Noon, false);
        memory.Advance(WorldKind.Overworld, Rain, 30f, Noon, false);
        float puddles = memory.Now.Puddles;

        memory.Advance(WorldKind.Overworld, null, 30f, Noon, false);

        memory.Now.Puddles.Should().BeGreaterThan(puddles, "the rain heard last goes on");
    }

    [Fact]
    public void The_rain_of_one_world_does_not_fall_on_the_next_before_it_is_heard_of()
    {
        WeatherMemory memory = new();
        memory.Advance(WorldKind.TownHub, 0f, 0f, Noon, false);
        memory.Advance(WorldKind.Overworld, Rain, 0f, Noon, false);
        memory.Advance(WorldKind.TownHub, null, 60f, Noon, false);

        memory.Now.Wet.Should().Be(0f);
    }

    [Fact]
    public void A_capture_past_replaces_the_first_word()
    {
        WeatherMemory memory = new(new WeatherPast(200f, 40f));
        memory.Advance(WorldKind.Overworld, 0f, 0f, Noon, false);

        memory.Now.Wet.Should().BeApproximately(1f - (40f / 120f), 1e-5f);
        memory.Now.Puddles.Should().BeApproximately(1f - (40f / 240f), 1e-5f);
        memory.Now.SunOnWet.Should().BeApproximately(40f, 1e-3f);
    }

    [Fact]
    public void CARBON_WEATHER_PAST_is_read_from_the_environment()
    {
        DesktopOptions options = DesktopOptions.FromEnvironment(TestMachine.Paths(), TestMachine.Resources, name => name == "CARBON_WEATHER_PAST" ? "200,40" : null);

        options.View.WeatherPast.Should().Be(new WeatherPast(200f, 40f));
        DesktopOptions.FromEnvironment(TestMachine.Paths(), TestMachine.Resources, _ => null).View.WeatherPast.Should().BeNull();
    }
}
