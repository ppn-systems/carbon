// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Progression.Achievements;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary>ADR-108: what counts in Creative Mode and before the saved progress arrives.</summary>
public sealed class AchievementTallyTests
{
    private const AchievementCounter Kills = AchievementCounter.MonsterKills;
    private static readonly AchievementCatalog s_catalog = AchievementCatalog.Embedded;

    [Fact]
    public void Count_BeforeTheLoad_ChangesButEarnsNothing()
    {
        AchievementTally tally = new(s_catalog);

        tally.Count(Kills, 10U, sum: true, out List<AchievementDefinition>? early).Should().BeTrue();
        early.Should().BeNull();

        tally.Load(saved: null, history: default, out bool changed)!.Select(d => d.Id).Should().Equal("kill_10");
        changed.Should().BeTrue();
    }

    [Fact]
    public void Creative_CountsAndHoldsNothing_ButKeepsTheHistory()
    {
        AchievementTally tally = new(s_catalog) { IsCreative = true };
        uint[] history = new uint[AchievementCatalog.CounterCount];
        history[(int)Kills] = 100U;

        tally.Count(Kills, 5U, sum: true, out _).Should().BeFalse();
        tally.Hold(AchievementCounter.Friends, 1U).Should().BeFalse();
        tally.Load(saved: null, history, out _).Should().BeNull("history is earned without a notice");

        tally.Progress.Counters[(int)Kills].Should().Be(100U);
        tally.Progress.Counters[(int)AchievementCounter.Friends].Should().Be(0U);
        tally.Progress.EarnedIds().Should().Contain("kill_100").And.NotContain("friend_1");
    }

    [Fact]
    public void Hold_BeforeTheLoad_WaitsForIt_AndAfterItEarnsAtOnce()
    {
        AchievementTally tally = new(s_catalog);

        tally.Hold(Kills, 10U).Should().BeFalse();
        tally.Progress.Counters[(int)Kills].Should().Be(0U);
        tally.Load(saved: null, history: default, out _).Should().BeNull();
        tally.Progress.EarnedIds().Should().Equal("kill_10");

        tally.Hold(AchievementCounter.Friends, 1U).Should().BeTrue();
        tally.Hold(AchievementCounter.Friends, 1U).Should().BeFalse();
        tally.Progress.EarnedIds().Should().Contain("friend_1");
    }

    [Fact]
    public void TrySelectTitle_NeedsTheAchievement_AndSaysWhetherItChanged()
    {
        AchievementTally tally = new(s_catalog);
        tally.Load(saved: null, history: default, out _);

        tally.TrySelectTitle("slayer", out bool refused).Should().BeFalse();
        refused.Should().BeFalse();
        tally.Count(Kills, 1_000U, sum: true, out _);
        tally.TrySelectTitle("slayer", out bool first).Should().BeTrue();
        tally.TrySelectTitle("slayer", out bool again).Should().BeTrue();

        first.Should().BeTrue();
        again.Should().BeFalse();
    }
}
