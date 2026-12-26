// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Attacks;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

public sealed class SwingIntervalTests
{
    [Theory]
    [InlineData(30, 1f, 15f)]
    [InlineData(30, 0f, 15f)]
    [InlineData(30, 0.5f, 15f)]
    [InlineData(30, 1.02f, 14.705883f)]
    [InlineData(30, 1.23f, 12.195122f)]
    [InlineData(30, 1.5f, 10f)]
    [InlineData(30, 3f, 5f)]
    [InlineData(30, 10f, 5f)]
    [InlineData(20, 1f, 10f)]
    [InlineData(10, 1f, 10f)]
    [InlineData(10, 4f, 5f)]
    [InlineData(21, 1f, 10f)]
    [InlineData(31, 1f, 15f)]
    [InlineData(60, 1f, 30f)]
    [InlineData(60, 1.3f, 23.076923f)]
    [InlineData(128, 2f, 32f)]
    public void Ticks_AtSpeedAndTickRate_IsAsRecorded(int tickRate, float speed, float expected) =>
        SwingInterval.Ticks(tickRate, speed).Should().Be(expected);
}
