// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

public sealed class WeightedPickTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 0)]
    [InlineData(3, 2)]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    public void Takes_WalkingTheWeights_TakesTheEntryTheRollFallsOn(int roll, int expected)
    {
        int[] weights = [3, 0, 2, 1];
        WeightedPick pick = new(roll);

        int taken = -1;
        for (int i = 0; i < weights.Length && taken < 0; i++)
        {
            taken = pick.Takes(weights[i]) ? i : -1;
        }

        taken.Should().Be(expected, "an entry of weight zero is never taken");
    }

    [Fact]
    public void Draw_TakesExactlyOneNumberOfTheStream()
    {
        DeterministicRandom drawn = new(203UL);
        DeterministicRandom stream = new(203UL);

        _ = WeightedPick.Draw(10, ref drawn);
        _ = stream.NextInt(0, 10);

        drawn.NextULong().Should().Be(stream.NextULong());
    }

    [Fact]
    public void Draw_AfterWarmUp_AllocatesNothing()
    {
        DeterministicRandom random = new(203UL);

        AllocationResult result = AllocationProbe.Measure(1000, 1000, iteration =>
        {
            WeightedPick pick = WeightedPick.Draw(6, ref random);
            _ = pick.Takes(3);
            _ = pick.Takes(3);
        });

        result.Bytes.Should().Be(0L, result.ToString());
    }
}
