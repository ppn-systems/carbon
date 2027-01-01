// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Networking.Singleplayer;
using Carbon.Economy.Rules;
using Carbon.Host.Launch;
using Carbon.Hosting.Launch;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The names the launcher sets for a world's rules are those the host reads (ADR-202 D1).</summary>
public sealed class LocalWorldRulesVariablesTests
{
    [Fact]
    public void LaunchedWorld_TheHostReadsEveryRuleTheLauncherSet()
    {
        // Every value differs from the usual one, so a name the host does not read shows.
        WorldRules rules = new()
        {
            Difficulty = Difficulty.Harsh,
            PowerRate = 5,
            GrowthRate = 4,
            TrainingRate = 2,
            Festival = Carbon.Contracts.Common.Seasons.SeasonKind.Halloween,
        };
        LocalWorldEntry world = new("w", "W", 1UL, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "w", "w.db") { Rules = rules };

        (ProcessStartInfo startInfo, _, _, _) = LocalHostLaunchOptions.CreateStartInfo("host", ".", world);
        ServerLaunch launch = LaunchReader.Read(
            new HostRuntimeOptions(),
            name => startInfo.Environment.TryGetValue(name, out string? value) ? value : null,
            ["--singleplayer"]);

        launch.Singleplayer!.Rules.Should().Be(rules);
    }

    [Fact]
    public void LaunchedWorld_TheHostReadsItsName_AndNoRedirectionOfItsCalls()
    {
        LocalWorldEntry world = new("w", "Minh's Valley", 1UL, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "w", "w.db");

        (ProcessStartInfo startInfo, _, _, _) = LocalHostLaunchOptions.CreateStartInfo("host", ".", world);
        ServerLaunch launch = LaunchReader.Read(
            new HostRuntimeOptions(),
            name => startInfo.Environment.TryGetValue(name, out string? value) ? value : null,
            ["--singleplayer"]);

        launch.Singleplayer!.WorldName.Should().Be("Minh's Valley");
        launch.Singleplayer.CallTo.Should().BeNull();
    }
}
