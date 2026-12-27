// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>One wind for every client (docs/art/look.md, one wind): a clock that follows the server's time.</summary>
public sealed class WindTests
{
    private const float Frame = 1f / 60f;

    [Fact]
    public void Two_clients_that_started_apart_see_one_wind()
    {
        WindClock early = new();
        WindClock late = new();
        double server = 5000.0;
        for (int i = 0; i < 600; i++)
        {
            early.Advance(Frame, server);
            server += Frame;
        }

        for (int i = 0; i < 60; i++)
        {
            early.Advance(Frame, server);
            late.Advance(Frame, server);
            server += Frame;
        }

        late.Time.Should().BeApproximately(early.Time, 0.01f);
        Vector2 tree = new(40_000f, -7_000f);
        new WindField(late.Time, 0.5f).Sway(tree, 1f).Should().BeApproximately(new WindField(early.Time, 0.5f).Sway(tree, 1f), 0.05f);
    }

    [Fact]
    public void The_wind_does_not_jump_when_the_server_time_is_corrected_or_the_hour_wraps()
    {
        WindClock clock = new();
        double server = 3598.0;
        clock.Advance(Frame, server);
        Vector2 tree = new(1200f, -340f);
        float lean = new WindField(clock.Time, 0.4f).Sway(tree, 1f);
        for (int i = 1; i < 600; i++)
        {
            server += Frame;

            // A correction of most of a second either way, which is closed slowly.
            double heard = server + (i is > 200 and < 400 ? 0.8 : -0.3);
            float before = clock.Time;
            clock.Advance(Frame, heard);
            float passed = (clock.Time - before + WindClock.Period) % WindClock.Period;
            passed.Should().BeInRange(Frame * 0.93f, Frame * 1.07f, $"the clock never jumps nor runs backwards (frame {i})");
            float now = new WindField(clock.Time, 0.4f).Sway(tree, 1f);
            MathF.Abs(now - lean).Should().BeLessThan(0.35f, $"the hour wraps unseen (frame {i})");
            lean = now;
        }
    }

    [Fact]
    public void A_gap_of_more_than_a_second_is_jumped()
    {
        WindClock clock = new();
        clock.Advance(Frame, 100.0);
        clock.Time.Should().BeApproximately(100f, 0.01f);
        clock.Advance(Frame, 700.0);
        clock.Time.Should().BeApproximately(700f, 0.01f);
    }

    [Fact]
    public void A_server_time_heard_once_runs_on_between_two_words()
    {
        WindClock clock = new();
        for (int i = 0; i < 600; i++)
        {
            clock.Advance(Frame, 100.0);
        }

        clock.Time.Should().BeApproximately(100f + (599 * Frame), 0.02f, "a still world sends no news for seconds");
    }

    [Fact]
    public void Offline_the_wind_runs_on()
    {
        WindClock clock = new();
        clock.Advance(1f, null);
        clock.Advance(1f, null);
        clock.Time.Should().Be(2f);
    }
}
