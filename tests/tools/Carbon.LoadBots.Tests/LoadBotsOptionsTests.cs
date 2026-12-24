// Copyright (c) 2026 PPN Systems. All rights reserved.

using FluentAssertions;
using Xunit;

namespace Carbon.LoadBots.Tests;

public sealed class LoadBotsOptionsTests
{
    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("127.8.9.1", true)]
    [InlineData("::1", true)]
    [InlineData("LocalHost", true)]
    [InlineData("192.0.2.7", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("play.example.org", false)]
    [InlineData("localhost.example.org", false)]
    public void TryParse_Host_RefusesEverythingButLoopback(string host, bool accepted) =>
        LoadBotsOptions.TryParse(["--host", host], out _, out string error).Should().Be(accepted, error);

    [Fact]
    public void TryParse_RemoteHostWithTheFlag_IsAcceptedAndNeverStartsAHost()
    {
        LoadBotsOptions.TryParse(["--host", "192.0.2.7", "--allow-remote"], out LoadBotsOptions options, out _).Should().BeTrue();

        options.TcpPort.Should().Be(57207);
    }

    [Theory]
    [InlineData(300, 60)]
    [InlineData(1800, 360)]
    public void TryParse_WithoutAWarmUp_TakesAFifthOfTheRunAndAtLeastAMinute(int seconds, int warmup)
    {
        LoadBotsOptions.TryParse(["--seconds", seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)], out LoadBotsOptions options, out _)
            .Should().BeTrue();

        options.WarmupSeconds.Should().Be(warmup);
        options.Bots.Should().Be(50);
    }

    [Theory]
    [InlineData("--seconds", "60")]
    [InlineData("--bots", "0")]
    [InlineData("--bots", "many")]
    [InlineData("--speed", "3")]
    public void TryParse_ARunThatCannotBeMeasured_IsRefused(string name, string value)
    {
        LoadBotsOptions.TryParse([name, value], out _, out string error).Should().BeFalse();

        error.Should().NotBeEmpty();
    }
}
