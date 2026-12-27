// Copyright (c) 2026 PPN Systems. All rights reserved.

using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

public sealed class ThornsRuleTests
{
    [Theory]
    [InlineData(0f, 0.25f, 0f, 0.25f)]
    [InlineData(0.25f, 0.5f, 0f, 0.75f)]
    [InlineData(0.75f, 0.25f, 1f, 0f)]
    [InlineData(0.5f, 2.75f, 3f, 0.25f)]
    [InlineData(0f, 4f, 4f, 0f)]
    public void TakeWholePoints_ReflectsWholePointsAndKeepsTheRest(float carry, float share, float whole, float left)
    {
        ThornsRule.TakeWholePoints(carry, share, out float kept).Should().Be(whole);
        kept.Should().Be(left);
    }
}
