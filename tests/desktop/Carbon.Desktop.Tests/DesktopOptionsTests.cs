// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Launch;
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

        DesktopOptions options = DesktopOptions.FromEnvironment(TestMachine.Paths(), TestMachine.Resources, k => env.GetValueOrDefault(k));

        options.View.FocusBiome.Should().Be(BiomeKind.RedMesa);
        options.Automation.AutoWalk.Should().Be((1f, 0.5f));
    }

    [Theory]
    [InlineData("1,0.5,3", 3f)]
    [InlineData("1,0.5", float.PositiveInfinity)]
    public void FromEnvironment_AutoWalk_LastsAsLongAsItsThirdValue(string raw, float seconds)
    {
        DesktopOptions options = DesktopOptions.FromEnvironment(TestMachine.Paths(), TestMachine.Resources, k => k == "CARBON_AUTO_WALK" ? raw : null);

        options.Automation.AutoWalk.Should().Be((1f, 0.5f));
        options.Automation.AutoWalkSeconds.Should().Be(seconds);
    }

    [Theory]
    [InlineData("vi", "vi")]
    [InlineData("xx", "xx")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void FromEnvironment_Language_IsTheForcedOneOrNone(string? raw, string? language)
    {
        DesktopOptions options = DesktopOptions.FromEnvironment(TestMachine.Paths(), TestMachine.Resources, k => k == "CARBON_LANG" ? raw : null);

        options.View.Language.Should().Be(language);
    }

    [Fact]
    public void ServerOptions_Printed_LeaveThePasswordOut()
    {
        ServerOptions server = new() { ServerHost = "play.example", Username = "kestrel", Password = "s3cret-word" };

        string printed = server.ToString();

        printed.Should().Contain("play.example").And.Contain("kestrel").And.NotContain("s3cret-word").And.NotContain("Password");
    }

    [Theory]
    [InlineData("1920x1080", 1920, 1080)]
    [InlineData(" 2560X1440 ", 2560, 1440)]
    public void FromEnvironment_WindowSize_ParsesWxH(string raw, int width, int height)
    {
        DesktopOptions options = DesktopOptions.FromEnvironment(TestMachine.Paths(), TestMachine.Resources, k => k == "CARBON_WINDOW_SIZE" ? raw : null);

        options.View.WindowSize.Should().Be((width, height));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("1920")]
    [InlineData("100x100")]
    [InlineData("wide")]
    public void FromEnvironment_NoUsableWindowSize_ForcesNone(string? raw)
    {
        DesktopOptions options = DesktopOptions.FromEnvironment(TestMachine.Paths(), TestMachine.Resources, k => k == "CARBON_WINDOW_SIZE" ? raw : null);

        options.View.WindowSize.Should().BeNull();
    }

    [Fact]
    public void FromEnvironment_UnknownFocusBiome_IsIgnored()
    {
        DesktopOptions options = DesktopOptions.FromEnvironment(TestMachine.Paths(), TestMachine.Resources, k => k == "CARBON_FOCUS_BIOME" ? "Moon" : null);

        options.View.FocusBiome.Should().BeNull();
        options.Automation.AutoWalk.Should().BeNull();
    }

    [Theory]
    [InlineData("0.55", 0.55f)]
    [InlineData("500", 60f)]
    [InlineData("-1", 0f)]
    [InlineData("fast", 0f)]
    [InlineData(null, 0f)]
    public void FromEnvironment_AutoAttack_ParsesClampedSeconds(string? value, float expected)
    {
        DesktopOptions options = DesktopOptions.FromEnvironment(TestMachine.Paths(), TestMachine.Resources, k => k == "CARBON_AUTO_ATTACK" ? value : null);

        options.Automation.AutoAttackSeconds.Should().BeApproximately(expected, 1e-4f, "CARBON_AUTO_ATTACK is seconds between swings, 0 = off");
    }
}
