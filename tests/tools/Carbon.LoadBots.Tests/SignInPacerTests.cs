// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using FluentAssertions;
using Xunit;

namespace Carbon.LoadBots.Tests;

/// <summary>The sign-ins of all bots are spaced, however many ask at once.</summary>
public sealed class SignInPacerTests
{
    [Fact]
    public void Reserve_CallsAtOnce_GetTurnsOneSpacingApartAndAQuietPauseIsNotSavedUp()
    {
        SteppedTime time = new();
        SignInPacer pacer = new(TimeSpan.FromSeconds(1), time);

        pacer.Reserve().Should().Be(TimeSpan.Zero);
        pacer.Reserve().Should().Be(TimeSpan.FromSeconds(1));
        pacer.Reserve().Should().Be(TimeSpan.FromSeconds(2));

        time.Now += TimeSpan.FromSeconds(60);

        pacer.Reserve().Should().Be(TimeSpan.Zero);
        pacer.Reserve().Should().Be(TimeSpan.FromSeconds(1));
    }

    private sealed class SteppedTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => this.Now;
    }
}
