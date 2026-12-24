// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Math;
using FluentAssertions;
using Xunit;

namespace Carbon.Primitives.Tests;

public sealed class DeterministicMathTests
{
    [Theory]
    [InlineData(0, 16, 0)]
    [InlineData(1, 16, 0)]
    [InlineData(15, 16, 0)]
    [InlineData(16, 16, 1)]
    [InlineData(17, 16, 1)]
    [InlineData(-1, 16, -1)]
    [InlineData(-15, 16, -1)]
    [InlineData(-16, 16, -1)]
    [InlineData(-17, 16, -2)]
    [InlineData(-31, 16, -2)]
    [InlineData(-32, 16, -2)]
    [InlineData(-33, 16, -3)]
    [InlineData(-5, 1, -5)]
    [InlineData(int.MaxValue, 512, 4194303)]
    [InlineData(int.MinValue, 512, -4194304)]
    public void FloorDiv_PositiveDivisor_RoundsTowardNegativeInfinity(int value, int divisor, int expected) =>
        DeterministicMath.FloorDiv(value, divisor).Should().Be(expected);
}
