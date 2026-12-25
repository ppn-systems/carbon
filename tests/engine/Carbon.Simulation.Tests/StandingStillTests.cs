// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Simulation.Tests;

/// <summary>The one rule of a dig and a cast: where it began, and no health lost.</summary>
public sealed class StandingStillTests
{
    private static readonly Vector2 s_start = new(100f, 200f);

    [Theory]
    [InlineData(0f, 0f, 50f, false)]
    [InlineData(2f, 0f, 50f, false)]
    [InlineData(0f, -2f, 50f, false)]
    [InlineData(2.01f, 0f, 50f, true)]
    [InlineData(1.5f, 1.5f, 50f, true)]
    [InlineData(0f, 0f, 49.9f, true)]
    [InlineData(0f, 0f, 60f, false)]
    public void IsBroken_ByADriftOrALoss_AsMeasured(float dx, float dy, float health, bool broken) =>
        new StandingStill(s_start, 50f).IsBroken(s_start + new Vector2(dx, dy), health).Should().Be(broken);

    [Fact]
    public void IsBroken_AfterHealingWasSeen_CountsALossFromThere()
    {
        StandingStill still = new(s_start, 50f);
        still.See(60f);

        still.IsBroken(s_start, 55f).Should().BeTrue();
        still.Origin.Should().Be(s_start);
    }
}
