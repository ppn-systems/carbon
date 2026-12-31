// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Networking.Activities;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The fireworks the client shows (ADR-109 D5): each for a short while, the oldest dropped first.</summary>
public sealed class SeasonSessionTests
{
    [Fact]
    public void Firework_IsShownWithItsAge_ThenGoes()
    {
        ManualClock clock = new();
        FireworkShow show = new(clock);
        FireworkView[] shown = new FireworkView[24];

        show.Add(new Vector2(3f, 4f), 2);
        clock.Advance(TimeSpan.FromSeconds(1.0));

        show.Copy(shown).Should().Be(1);
        shown[0].Should().Be(new FireworkView(new Vector2(3f, 4f), 2, 1f, 1));
        clock.Advance(TimeSpan.FromSeconds(2.0));
        show.Copy(shown).Should().Be(0);
    }

    [Fact]
    public void Fireworks_BeyondTheCapacity_ReplaceTheOldest_AndClearForgetsThem()
    {
        FireworkShow show = new(new ManualClock());
        FireworkView[] shown = new FireworkView[24];
        for (int i = 0; i < 30; i++)
        {
            show.Add(new Vector2(i, 0f), 1);
        }

        show.Copy(shown).Should().Be(24);
        show.Clear();
        show.Copy(shown).Should().Be(0);

        // Whoever heard the thirty must not take the next for one of them.
        show.Add(Vector2.Zero, 1);
        show.Copy(shown).Should().Be(1);
        shown[0].Number.Should().Be(31);
    }
}
