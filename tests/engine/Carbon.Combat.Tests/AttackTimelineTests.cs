// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Attacks;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

public sealed class AttackTimelineTests
{
    [Theory]
    [InlineData(4U, 2U, 5U, "Windup:4 Travel:2 Active:1 Recovery:5 None:0")]
    [InlineData(4U, 0U, 0U, "Windup:4 Active:1 None:0")]
    [InlineData(0U, 3U, 2U, "Travel:3 Active:1 Recovery:2 None:0")]
    public void Advance_ThroughAProfile_VisitsOnlyThePhasesThatLast(uint windup, uint travel, uint recovery, string expected)
    {
        AttackProfile profile = new() { WindupTicks = windup, TravelTicks = travel, ActiveTicks = 1, RecoveryTicks = recovery };
        AttackStateComponent state = default;
        List<string> phases = [];

        do
        {
            state = AttackTimeline.Advance(state with { PhaseElapsedTicks = 7 }, in profile);
            state.PhaseElapsedTicks.Should().Be(0U);
            phases.Add($"{state.Phase}:{state.PhaseDurationTicks}");
        }
        while (state.Phase != AttackPhase.None && phases.Count < 8); // a timeline that never ends fails, not hangs

        string.Join(' ', phases).Should().Be(expected);
    }
}
