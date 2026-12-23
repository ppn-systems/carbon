// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Desktop.Networking.Session;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The fireworks the client shows (ADR-109 D5): each for a short while, the oldest dropped first.</summary>
public sealed class SeasonSessionTests
{
    [Fact]
    public void Firework_IsShownWithItsAge_ThenGoes()
    {
        Clock clock = new();
        FireworkShow show = new(clock);
        FireworkView[] shown = new FireworkView[24];

        show.Add(new Vector2(3f, 4f), 2);
        clock.Advance(1.0);

        show.Copy(shown).Should().Be(1);
        shown[0].Should().Be(new FireworkView(new Vector2(3f, 4f), 2, 1f));
        clock.Advance(2.0);
        show.Copy(shown).Should().Be(0);
    }

    [Fact]
    public void Fireworks_BeyondTheCapacity_ReplaceTheOldest_AndClearForgetsThem()
    {
        FireworkShow show = new(new Clock());
        FireworkView[] shown = new FireworkView[24];
        for (int i = 0; i < 30; i++)
        {
            show.Add(new Vector2(i, 0f), 1);
        }

        show.Copy(shown).Should().Be(24);
        show.Clear();
        show.Copy(shown).Should().Be(0);
    }

    private sealed class Clock : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(double seconds) => _ticks += (long)(seconds * TimeSpan.TicksPerSecond);
    }
}
