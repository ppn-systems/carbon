// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Maps.Biomes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class DesktopOptionsTests
{
    [Fact]
    public void FromEnvironment_FocusBiomeAndAutoWalk_AreParsed()
    {
        Dictionary<string, string> env = new()
        {
            ["CARBON_FOCUS_BIOME"] = "redmesa",
            ["CARBON_AUTO_WALK"] = "1,0.5",
        };

        DesktopOptions options = DesktopOptions.FromEnvironment(k => env.GetValueOrDefault(k));

        options.FocusBiome.Should().Be(BiomeKind.RedMesa);
        options.AutoWalk.Should().Be((1f, 0.5f));
    }

    [Theory]
    [InlineData("1,0.5,3", 3f)]
    [InlineData("1,0.5", float.PositiveInfinity)]
    public void FromEnvironment_AutoWalk_LastsAsLongAsItsThirdValue(string raw, float seconds)
    {
        DesktopOptions options = DesktopOptions.FromEnvironment(k => k == "CARBON_AUTO_WALK" ? raw : null);

        options.AutoWalk.Should().Be((1f, 0.5f));
        options.AutoWalkSeconds.Should().Be(seconds);
    }

    [Theory]
    [InlineData("vi", "vi")]
    [InlineData("xx", "xx")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void FromEnvironment_Language_IsTheForcedOneOrNone(string? raw, string? language)
    {
        DesktopOptions options = DesktopOptions.FromEnvironment(k => k == "CARBON_LANG" ? raw : null);

        options.Language.Should().Be(language);
    }

    [Theory]
    [InlineData("1920x1080", 1920, 1080)]
    [InlineData(" 2560X1440 ", 2560, 1440)]
    public void FromEnvironment_WindowSize_ParsesWxH(string raw, int width, int height)
    {
        DesktopOptions options = DesktopOptions.FromEnvironment(k => k == "CARBON_WINDOW_SIZE" ? raw : null);

        options.WindowSize.Should().Be((width, height));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("1920")]
    [InlineData("100x100")]
    [InlineData("wide")]
    public void FromEnvironment_NoUsableWindowSize_ForcesNone(string? raw)
    {
        DesktopOptions options = DesktopOptions.FromEnvironment(k => k == "CARBON_WINDOW_SIZE" ? raw : null);

        options.WindowSize.Should().BeNull();
    }

    [Fact]
    public void FromEnvironment_UnknownFocusBiome_IsIgnored()
    {
        DesktopOptions options = DesktopOptions.FromEnvironment(k => k == "CARBON_FOCUS_BIOME" ? "Moon" : null);

        options.FocusBiome.Should().BeNull();
        options.AutoWalk.Should().BeNull();
    }

    [Theory]
    [InlineData("0.55", 0.55f)]
    [InlineData("500", 60f)]
    [InlineData("-1", 0f)]
    [InlineData("fast", 0f)]
    [InlineData(null, 0f)]
    public void FromEnvironment_AutoAttack_ParsesClampedSeconds(string? value, float expected)
    {
        DesktopOptions options = DesktopOptions.FromEnvironment(k => k == "CARBON_AUTO_ATTACK" ? value : null);

        options.AutoAttackSeconds.Should().BeApproximately(expected, 1e-4f, "CARBON_AUTO_ATTACK is seconds between swings, 0 = off");
    }
}
