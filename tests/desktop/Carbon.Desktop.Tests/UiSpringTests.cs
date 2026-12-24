// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The shared spring (docs/art/look.md rule 8).</summary>
public sealed class UiSpringTests
{
    [Theory]
    [InlineData(0.4f)]
    [InlineData(0.7f)]
    [InlineData(1f)]
    public void Step_AnyFrameRate_FollowsOnePath(float damping)
    {
        UiSpring fast = new(0f, 5f);
        UiSpring slow = new(0f, 5f);

        for (int i = 0; i < 24; i++)
        {
            _ = fast.Step(10f, 1f / 240f, reduceMotion: false, damping: damping);
        }

        _ = slow.Step(10f, 0.1f, reduceMotion: false, damping: damping);

        fast.Value.Should().BeApproximately(slow.Value, 1e-3f);
        fast.Velocity.Should().BeApproximately(slow.Velocity, 1e-2f);
    }

    [Theory]
    [InlineData(0.7f)]
    [InlineData(1f)]
    public void Step_GivenTime_RestsOnTheTarget(float damping)
    {
        UiSpring spring = new(0f);

        for (int i = 0; i < 120; i++)
        {
            _ = spring.Step(10f, 1f / 60f, reduceMotion: false, damping: damping);
        }

        spring.Value.Should().BeApproximately(10f, 1e-3f);
        spring.Velocity.Should().BeApproximately(0f, 1e-2f);
    }

    [Fact]
    public void Step_UnderDamped_OvershootsAndCriticallyDampedDoesNot()
    {
        Peak(0.5f).Should().BeGreaterThan(10.5f);
        Peak(1f).Should().BeLessThanOrEqualTo(10f);
    }

    [Fact]
    public void Step_LongFrame_StaysBounded()
    {
        UiSpring spring = new(0f);

        spring.Step(10f, 30f, reduceMotion: false).Should().BeApproximately(10f, 1e-3f);
    }

    [Fact]
    public void Step_ReduceMotion_LandsAtOnce()
    {
        UiSpring spring = new(0f, 500f);

        spring.Step(10f, 1f / 240f, reduceMotion: true).Should().Be(10f);
        spring.Velocity.Should().Be(0f);
    }

    [Fact]
    public void Step_NoTime_MovesNothing()
    {
        UiSpring spring = new(3f, 5f);

        spring.Step(10f, 0f, reduceMotion: false).Should().Be(3f);
        spring.Velocity.Should().Be(5f);
    }

    private static float Peak(float damping)
    {
        UiSpring spring = new(0f);
        float peak = 0f;
        for (int i = 0; i < 120; i++)
        {
            peak = MathF.Max(peak, spring.Step(10f, 1f / 60f, reduceMotion: false, damping: damping));
        }

        return peak;
    }
}
