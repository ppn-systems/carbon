// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Progression.Achievements;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary>The rules of a character's achievement progress (ADR-108).</summary>
public sealed class AchievementProgressTests
{
    private static readonly AchievementCatalog s_catalog = AchievementCatalog.LoadFromJson("""
        {"achievements":[
          {"id":"kill_five","group":"combat","counter":"monsterKills","goal":5,"title":"hunter"},
          {"id":"kill_ten","group":"combat","counter":"monsterKills","goal":10},
          {"id":"floor_three","group":"challenge","counter":"towerFloor","goal":3,"title":"climber"}]}
        """);

    private const AchievementCounter Kills = AchievementCounter.MonsterKills;
    private const AchievementCounter Floor = AchievementCounter.TowerFloor;

    [Fact]
    public void Add_SumsAndStopsAtTheMaximum()
    {
        AchievementProgress progress = new(s_catalog);

        progress.Add(Kills, 3).Should().BeTrue();
        progress.Add(Kills, 2).Should().BeTrue();
        progress.Counters[(int)Kills].Should().Be(5U);
        progress.Add(Kills, uint.MaxValue).Should().BeTrue();
        progress.Counters[(int)Kills].Should().Be(uint.MaxValue);
        progress.Add(Kills, 1).Should().BeFalse();
    }

    [Fact]
    public void Reach_KeepsTheBestValue()
    {
        AchievementProgress progress = new(s_catalog);

        progress.Reach(Floor, 4).Should().BeTrue();
        progress.Reach(Floor, 2).Should().BeFalse();

        progress.Counters[(int)Floor].Should().Be(4U);
    }

    [Fact]
    public void Earn_GivesEachAchievementOnce()
    {
        AchievementProgress progress = new(s_catalog);
        _ = progress.Add(Kills, 4);
        progress.Earn(Kills).Should().BeNull();
        _ = progress.Add(Kills, 1);

        progress.Earn(Kills)!.Select(a => a.Id).Should().Equal("kill_five");
        progress.Earn(Kills).Should().BeNull();
        progress.EarnedIds().Should().Equal("kill_five");
    }

    [Fact]
    public void TrySelectTitle_TakesOnlyAnEarnedTitleOrNone()
    {
        AchievementProgress progress = new(s_catalog);

        progress.TrySelectTitle("hunter").Should().BeFalse();
        _ = progress.Add(Kills, 5);
        _ = progress.Earn(Kills);
        progress.TrySelectTitle("hunter").Should().BeTrue();
        progress.TitleId.Should().Be("hunter");
        progress.TrySelectTitle(string.Empty).Should().BeTrue();
        progress.TitleId.Should().BeEmpty();
    }

    [Fact]
    public void Merge_EarnsWhatWasHeldSilentlyAndAnnouncesWhatHappenedSince()
    {
        AchievementProgress progress = new(s_catalog);
        _ = progress.Add(Kills, 4);
        AchievementProgress saved = new(s_catalog, [6U], [], string.Empty);
        uint[] seeds = new uint[AchievementCatalog.CounterCount];
        seeds[(int)Floor] = 3;

        System.Collections.Generic.List<AchievementDefinition>? announced = progress.Merge(saved, seeds, default, out bool changed);

        announced!.Select(a => a.Id).Should().Equal("kill_ten");
        progress.Counters[(int)Kills].Should().Be(10U);
        progress.EarnedIds().Should().Equal("kill_five", "kill_ten", "floor_three");
        changed.Should().BeTrue();
    }

    [Fact]
    public void Merge_TakesTheBetterOfABestValueAndDropsATitleNothingGrants()
    {
        AchievementProgress progress = new(s_catalog);
        _ = progress.Reach(Floor, 2);
        uint[] counters = new uint[AchievementCatalog.CounterCount];
        counters[(int)Floor] = 2;
        AchievementProgress saved = new(s_catalog, counters, [], "climber");

        progress.Merge(saved, default, default, out bool changed).Should().BeNull();

        progress.Counters[(int)Floor].Should().Be(2U);
        progress.TitleId.Should().BeEmpty();
        changed.Should().BeTrue();
    }

    [Fact]
    public void Merge_OfAnUpToDateRecordChangesNothing()
    {
        AchievementProgress progress = new(s_catalog);
        AchievementProgress saved = new(s_catalog, [5U], ["kill_five"], "hunter");

        progress.Merge(saved, default, default, out bool changed).Should().BeNull();

        progress.TitleId.Should().Be("hunter");
        changed.Should().BeFalse();
    }
}
