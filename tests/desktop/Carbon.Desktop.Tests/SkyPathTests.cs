// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.World.Sky.Clouds;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Where the clock puts sun and moon.</summary>
public sealed class SkyPathTests
{
    [Fact]
    public void The_sun_stands_higher_at_noon_than_at_dawn()
    {
        Vector2 dawn = CelestialPath.Sun(6.2f);
        Vector2 noon = CelestialPath.Sun(12f);
        Vector2 dusk = CelestialPath.Sun(18.5f);

        noon.Y.Should().BeLessThan(dawn.Y).And.BeLessThan(dusk.Y, "a share from the top");
        dawn.X.Should().BeLessThan(noon.X, "it rises on one side");
        dusk.X.Should().BeGreaterThan(noon.X, "and sets on the other");
        CelestialPath.Lowness(dawn).Should().BeGreaterThan(CelestialPath.Lowness(noon), "a low light is a warm one");
    }

    [Fact]
    public void Moon_AtMidnight_StandsHigherThanWhenItRises()
    {
        CelestialPath.Moon(0f).Y.Should().BeLessThan(CelestialPath.Moon(19f).Y);
        CelestialPath.Moon(19f).X.Should().BeLessThan(CelestialPath.Moon(0f).X).And.BeLessThan(CelestialPath.Moon(5f).X);
    }
}
