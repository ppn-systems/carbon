// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The time a paused world has lived, and which runs never pause one (ADR-199).</summary>
public sealed class PausableClockTests
{
    [Fact]
    public void PausableClock_WhileHeld_StandsAndThenGoesOnFromThere()
    {
        ManualClock machine = new();
        PausableClock clock = new(machine);
        long start = clock.GetTimestamp();
        machine.Advance(TimeSpan.FromSeconds(3));

        clock.Hold(held: true);
        clock.IsHeld.Should().BeTrue();
        machine.Advance(TimeSpan.FromSeconds(100));

        clock.GetElapsedTime(start).Should().Be(TimeSpan.FromSeconds(3));
        clock.GetUtcNow().Should().Be(ManualClock.DefaultStart.AddSeconds(3));
        clock.Hold(held: true);
        machine.Advance(TimeSpan.FromSeconds(1));
        clock.GetElapsedTime(start).Should().Be(TimeSpan.FromSeconds(3), "asked again, it still stands");

        clock.Hold(held: false);
        machine.Advance(TimeSpan.FromSeconds(2));

        clock.GetElapsedTime(start).Should().Be(TimeSpan.FromSeconds(5));
        clock.GetUtcNow().Should().Be(ManualClock.DefaultStart.AddSeconds(5));
        clock.Hold(held: false);
        clock.GetElapsedTime(start).Should().Be(TimeSpan.FromSeconds(5), "asked again, nothing changes");
    }

    [Theory]
    [InlineData(0, false, 0f, "", false)]
    [InlineData(1, false, 0f, "", true)]
    [InlineData(0, true, 0f, "", true)]
    [InlineData(0, false, 2f, "", true)]
    [InlineData(0, false, 0f, "settings", true)]
    public void DrivesItself_ARunWithoutAPlayer_IsOne(int captureFrames, bool autoExit, float attackSeconds, string modal, bool expected)
    {
        AutomationOptions options = new()
        {
            CaptureFrames = captureFrames,
            AutoExit = autoExit,
            AutoAttackSeconds = attackSeconds,
            CaptureModal = modal,
        };

        options.DrivesItself.Should().Be(expected);
    }
}
