// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Days;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>ADR-203 D8: who must lie abed for a night to pass, and when it is due.</summary>
public sealed class SharedNightRulesTests
{
    // players, abed -> everybody of two or more is abed, a falling sleep holds
    [Theory]
    [InlineData(0, 0, false, false)]
    [InlineData(1, 0, false, false)]
    [InlineData(1, 1, false, true)]
    [InlineData(2, 0, false, false)]
    [InlineData(2, 1, false, false)]
    [InlineData(2, 2, true, true)]
    [InlineData(3, 2, false, false)]
    [InlineData(3, 3, true, true)]
    [InlineData(8, 8, true, true)]
    public void WhoMustSleep(int players, int abed, bool everybody, bool holds)
    {
        SharedNightRules.IsEverybodyAbed(players, abed).Should().Be(everybody);
        SharedNightRules.Holds(players, abed).Should().Be(holds);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(149, false)]
    [InlineData(150, true)]
    [InlineData(151, true)]
    public void IsDue_AfterFiveSecondsAbed(int ticks, bool due) => SharedNightRules.IsDue(ticks, 30).Should().Be(due);
}
