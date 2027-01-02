// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Chapters 6 to 10 of the quest chain (ADR-121): skipping, the saved id, the chain's shape and its rewards.</summary>
public sealed class QuestChapterTests
{
    private const ulong Conn = QuestWorldFixture.Conn;
    private static readonly string s_configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(s_configDir);
    private static readonly QuestCatalog s_chain = QuestCatalog.Embedded;

    [Theory]
    [InlineData("together_rift_one")]
    [InlineData("together_rift_five")]
    [InlineData("together_boss")]
    public async Task Skip_OfAGroupQuest_OffersTheNextAndPaysNothing(string questId)
    {
        QuestWorldFixture f = new(quest: QuestWorldFixture.QuestAt(questId, hidden: true));
        long gold = f.Hero.Wallet.Gold;
        ulong power = f.Hero.Power;
        int[] bag = [.. f.Hero.Inventory.Slots.ToArray().Select(s => s.Quantity)];

        ValueTask<WorldMutationOutcome> skip = f.World.SubmitQuestSkipAsync(Conn);
        f.Step(1);

        (await skip.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        f.Quest.Should().Be(QuestWorldFixture.QuestAt(s_chain.IndexOf(questId) + 1, accepted: false, hidden: true));
        f.Hero.Wallet.Gold.Should().Be(gold);
        f.Hero.Power.Should().Be(power);
        f.Hero.Inventory.Slots.ToArray().Select(s => s.Quantity).Should().Equal(bag);
    }

    [Theory]
    [InlineData("first_hunt")]
    [InlineData("tower_five")]
    [InlineData("together_outpost")]
    public void Skip_OfAQuestOnePlayerCanDo_IsRefused(string questId)
    {
        QuestWorldFixture f = new(quest: QuestWorldFixture.QuestAt(questId));
        CharacterQuest before = f.Quest;

        f.World.TrySkipQuest(Conn).Should().Be(OpStatus.Invalid);

        f.Quest.Should().Be(before);
    }

    [Fact]
    public void Skip_InCreativeMode_IsForbidden()
    {
        QuestWorldFixture f = new(quest: QuestWorldFixture.QuestAt("together_boss"));
        f.World.CreativeModes.SetCreativeLocked(f.Hero, creative: true);

        f.World.TrySkipQuest(Conn).Should().Be(OpStatus.Forbidden);
    }

    [Fact]
    public void Entry_AfterTheChainWasReordered_StaysOnTheSameQuestWithItsProgress()
    {
        QuestCatalog reordered = Chain("""
            {"id":"b","chapter":1,"kind":"Kill","target":"wild_slime","count":5,"speaker":"elder","recommendedLevel":1},
            {"id":"a","chapter":1,"kind":"Kill","target":"wild_slime","count":5,"speaker":"elder","recommendedLevel":1}
            """);

        QuestWorldFixture f = new(quests: reordered, quest: new CharacterQuest(0, true, 3L, false, "a"));

        f.Quest.Should().Be(new CharacterQuest(1, true, 3L, false, "a"));
    }

    [Fact]
    public void Entry_WhoseQuestIsGone_StartsTheQuestAtThatPlaceAnew()
    {
        QuestCatalog changed = Chain("""
            {"id":"a","chapter":1,"kind":"Kill","target":"wild_slime","count":5,"speaker":"elder","recommendedLevel":1},
            {"id":"c","chapter":1,"kind":"Kill","target":"wild_slime","count":5,"speaker":"elder","recommendedLevel":1}
            """);

        QuestWorldFixture f = new(quests: changed, quest: new CharacterQuest(1, true, 4L, true, "b"));

        f.Quest.Should().Be(new CharacterQuest(1, false, 0L, true, "c"));
    }

    [Fact]
    public void Entry_WhoFinishedTheTwentyFive_SeesTheTwentySixthOpen()
    {
        QuestWorldFixture f = new(quest: new CharacterQuest(25, false, 0L, false));

        f.Quest.Should().Be(QuestWorldFixture.QuestAt(25, accepted: false));
        s_chain[25].Chapter.Should().Be(6);
        f.World.TryAcceptQuest(Conn).Should().Be(OpStatus.Ok);
    }

    [Fact]
    public void Chain_HasTenChapters_AndEveryGroupQuestFollowsASoloOne()
    {
        List<QuestDefinition> quests = [.. Enumerable.Range(0, s_chain.Count).Select(i => s_chain[i])];

        quests.Should().HaveCount(55);
        quests.Select(q => q.Chapter).Should().BeInAscendingOrder();
        for (int chapter = 1; chapter <= 10; chapter++)
        {
            quests.Count(q => q.Chapter == chapter).Should().Be(chapter <= 5 ? 5 : 6);
        }

        for (int i = 0; i < quests.Count; i++)
        {
            if (quests[i].CanSkip)
            {
                quests[i - 1].CanSkip.Should().BeFalse(quests[i].Id);
            }
        }

        s_chain.IndexOf("alchemist").Should().Be(s_chain.IndexOf("bone_hunt") + 2, "the badge goes to the smith in between");
        quests.Where(q => q.Kind == QuestGoalKind.TowerFloor).Should().OnlyContain(q => q.Count <= 30);
        quests.Where(q => q.Kind == QuestGoalKind.RiftTier).Select(q => q.Count).Should().Equal(1, 5);
        ((int)QuestGoalKind.TowerFloor, (int)QuestGoalKind.Tame, (int)QuestGoalKind.Outpost, (int)QuestGoalKind.SeaChest).Should().Be((12, 17, 18, 21));
    }

    [Fact]
    public void Chain_AsksOnlyForThingsThatCanBeBuiltAndCrafted()
    {
        foreach (QuestDefinition quest in Enumerable.Range(0, s_chain.Count).Select(i => s_chain[i]))
        {
            if (quest.Kind == QuestGoalKind.Craft)
            {
                uint item = s_economy.ItemRules.ItemCatalog.ResolveId(quest.Target);
                s_economy.ItemRules.Recipes.All.ToArray().Should().Contain(r => r.Output.ItemId == item, quest.Id);
            }
        }
    }

    // ADR-223 D10, D16: what each chapter holds and pays.
    [Fact]
    public void Chain_KeepsTheGoldAndPowerOfEachChapter_AndTellsTheRemovedQuestsNoMore()
    {
        List<QuestDefinition> quests = [.. Enumerable.Range(0, s_chain.Count).Select(i => s_chain[i])];
        (long Gold, long Xp)[] sums =
        [
            (115, 3000), (210, 5000), (300, 7000), (330, 9500), (400, 12000),
            (990, 227000), (1315, 364000), (1760, 521000), (2080, 631000), (2660, 935000),
        ];

        for (int chapter = 1; chapter <= 10; chapter++)
        {
            (quests.Where(q => q.Chapter == chapter).Sum(q => q.Gold), quests.Where(q => q.Chapter == chapter).Sum(q => q.Xp))
                .Should().Be(sums[chapter - 1], "chapter {0}", chapter);
        }

        quests.Select(q => q.Id).Should().NotContain(
            ["bat_wings", "stronger", "supplies", "mastery_level", "tower_forge", "tower_level", "together_hunt", "far_boots", "far_level", "storm_ready", "storm_level"]);
        // ADR-223 D5, D9: where the story stops for a scene, and where it asks for a choice.
        quests.Where(q => q.Scene.Length > 0).Select(q => (q.Id, q.Scene)).Should().Equal(
            ("first_bed", "warmth"), ("sharpen", "winters"), ("boar_trouble", "sinking"), ("alchemist", "badges"), ("first_boss", "first_ember"),
            ("land_breathes", "land_answers"), ("tower_fifteen", "fifteenth"), ("tower_asks", "who_climbed"),
            ("together_outpost", "confession"), ("together_boss", "standing_together"), ("far_titan", "four_wardens"),
            ("storm_summit", "memory"));
        quests.Where(q => q.Choice != QuestChoice.None).Select(q => (q.Id, q.Choice)).Should().Equal(
            ("first_boss", QuestChoice.FirstEmber), ("together_outpost", QuestChoice.Confession),
            ("far_titan", QuestChoice.Embers), ("storm_elder", QuestChoice.RootFire));
        quests.Select(q => q.RecommendedLevel).Should().BeInAscendingOrder();
        quests[^1].Id.Should().Be("storm_elder");
    }

    // ADR-121 D4: gold at most 20 minutes of hunting at the quest's level, and gold and Power of the 30 about 15 hours.
    [Fact]
    public void Rewards_OfChaptersSixToTen_StayWithinTheHuntingTheyAreWorth()
    {
        (int From, int Mid)[] levels = [(15, 22), (25, 35), (35, 45), (50, 57), (65, 72)];
        Dictionary<int, (double Power, double Hours)> run = File.ReadLines(Path.Combine(Carbon.Testing.RepositoryPaths.Root, "docs", "balance", "levels.csv"))
            .Skip(1)
            .Select(line => line.Split(','))
            .ToDictionary(
                c => int.Parse(c[0], CultureInfo.InvariantCulture),
                c => (double.Parse(c[1], CultureInfo.InvariantCulture), double.Parse(c[3], CultureInfo.InvariantCulture)));
        double hours = 0d;
        for (int i = 25; i < s_chain.Count; i++)
        {
            QuestDefinition quest = s_chain[i];
            (int from, int mid) = levels[quest.Chapter - 6];
            quest.Gold.Should().BeLessThanOrEqualTo((long)(s_economy.HunterIncome.GoldPerHour(from, from) / 3d), quest.Id);
            double powerPerHour = (run[mid + 5].Power - run[mid - 5].Power) / (run[mid + 5].Hours - run[mid - 5].Hours);
            hours += (quest.Gold / s_economy.HunterIncome.GoldPerHour(mid, mid)) + (quest.Xp / powerPerHour);
        }

        hours.Should().BeInRange(13d, 17d);
    }

    private static QuestCatalog Chain(string quests) => QuestCatalog.LoadFromJson($$"""{"version":1,"quests":[{{quests}}]}""");
}
