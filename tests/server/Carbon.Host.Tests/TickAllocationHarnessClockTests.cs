// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps;
using Carbon.Economy;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The allocation guards run on a clock of their own: on the system clock a world boss warning (ADR-102) fell into a
/// measured window whenever the real day stood at hh:50 of an odd UTC hour.
/// </summary>
public sealed class TickAllocationHarnessClockTests
{
    [Fact]
    public void DefaultClock_MovesWithTheWorldsTicks_AndNoWorldBossComes()
    {
        string configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)
            ?? throw new InvalidOperationException("the host ships resources/config next to its binaries");
        using TickAllocationHarness harness = TickAllocationHarness.Create(players: 1, economy: GameEconomy.LoadFromDirectory(configDir));
        for (int i = 0; i < 300; i++)
        {
            harness.Step();
        }

        harness.World.StepFixedTick();

        DateTimeOffset expected = TickAllocationHarness.DefaultClockStart.AddSeconds(301d / 30d);
        harness.Time.GetUtcNow().Should().BeCloseTo(expected, TimeSpan.FromMilliseconds(1));
        harness.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.None);
        harness.World.WorldBoss.WorldBossSearching.Should().BeFalse();
    }
}
