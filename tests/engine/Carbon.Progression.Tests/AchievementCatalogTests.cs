// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using Carbon.Progression.Achievements;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary><c>achievements.json</c> (ADR-108): the shipped list is whole and a broken one is refused.</summary>
public sealed class AchievementCatalogTests
{
    [Fact]
    public void Shipped_HasFiftyTwoAchievementsAndTwentyTitles_WithEveryIdOnce()
    {
        AchievementCatalog catalog = AchievementCatalog.LoadEmbedded();

        catalog.Achievements.Should().HaveCount(52);
        catalog.Achievements.Select(a => a.Id).Should().OnlyHaveUniqueItems();
        catalog.Achievements.Where(a => a.Title.Length > 0).Select(a => a.Title).Should().OnlyHaveUniqueItems().And.HaveCount(20);
        catalog.Achievements.GroupBy(a => a.Group).Should().HaveCount(7).And.OnlyContain(g => g.Count() <= 9, "the tab lists nine rows");
        catalog.Achievements.Select(a => a.Counter).Distinct().Should().HaveCount(Enum.GetValues<AchievementCounter>().Length, "no counter is counted for nothing");
    }

    // ADR-223 D6: the two ends of the story stay out of the list until one of them is earned.
    [Fact]
    public void Shipped_OnlyTheStorysTitles_AreListedNoSoonerThanEarned()
    {
        AchievementDefinition[] hidden = [.. AchievementCatalog.LoadEmbedded().Achievements.Where(a => !a.IsListed(earned: false))];

        hidden.Select(a => (a.Title, a.Counter)).Should().Equal(
            ("fire_keeper", AchievementCounter.FireKept), ("fire_returner", AchievementCounter.FireReturned));
        hidden.Should().OnlyContain(a => a.IsListed(true) && !a.Rare, "a rare one is told to the guild, and this one tells the end");
    }

    [Fact]
    public void Shipped_CountsTheFirstWayDown_AndAllFourRegionsBelow()
    {
        AchievementCatalog catalog = AchievementCatalog.LoadEmbedded();

        catalog.For(AchievementCounter.Descents).ToArray().Select(a => a.Goal).Should().Equal(1U);
        catalog.For(AchievementCounter.DeepRegions).ToArray().Select(a => (a.Goal, a.Title)).Should().Equal((4U, "deepwalker"));
    }

    [Theory]
    [InlineData(AchievementCounter.RiftTier, new uint[] { 5U, 12U, 20U })]
    [InlineData(AchievementCounter.WorldBossWins, new uint[] { 1U, 10U, 50U })]
    public void Shipped_RiftAndWorldBossSteps_EndInATitle(AchievementCounter counter, uint[] goals)
    {
        AchievementDefinition[] steps = [.. AchievementCatalog.LoadEmbedded().Achievements.Where(a => a.Counter == counter)];

        steps.Select(a => a.Goal).Should().Equal(goals);
        steps.Select(a => a.Title.Length > 0).Should().Equal(false, false, true);
    }

    [Theory]
    [InlineData("""{"version":1,"achievements":[{"id":"a","group":"Combat","counter":"Fished","goal":1},{"id":"a","group":"Combat","counter":"Fished","goal":2}]}""")]
    [InlineData("""{"version":1,"achievements":[{"id":"Bad Id","group":"Combat","counter":"Fished","goal":1}]}""")]
    [InlineData("""{"version":1,"achievements":[{"id":"a","group":"Combat","counter":"Fished","goal":0}]}""")]
    [InlineData("""{"version":1,"achievements":[{"group":"Combat","counter":"Fished","goal":1}]}""")]
    [InlineData("""{"version":1,"achievements":[{"id":"a","group":"Combat","counter":"Fished","goal":1,"title":"t"},{"id":"b","group":"Combat","counter":"Fished","goal":2,"title":"t"}]}""")]
    public void BrokenDocument_IsRefused(string json) =>
        FluentActions.Invoking(() => AchievementCatalog.LoadFromJson(json)).Should().Throw<InvalidDataException>();

    [Fact]
    public void AchievementWithoutATitle_LoadsWithAnEmptyOne() =>
        AchievementCatalog.LoadFromJson("""{"version":1,"achievements":[{"id":"a","group":"Life","counter":"Fished","goal":1}]}""")
            .Achievements[0].Title.Should().BeEmpty();
}
