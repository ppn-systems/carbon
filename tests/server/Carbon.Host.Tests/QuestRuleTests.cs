// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Creatures;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Maps.Biomes;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The rules of the quest chain (ADR-107): what counts, when rewards are paid and what is kept.</summary>
public sealed class QuestRuleTests
{
    private const ulong Conn = QuestWorldFixture.Conn;
    private static readonly string s_configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(s_configDir);

    [Theory]
    [InlineData("first_hunt")]
    [InlineData("first_blade")]
    [InlineData("first_fire")]
    [InlineData("first_night")]
    [InlineData("first_catch")]
    [InlineData("sharpen")]
    [InlineData("deep_forest")]
    [InlineData("first_boss")]
    public void Deed_BeforeAndAfterAcceptance_CountsOncePerEventOnlyAfter(string questId)
    {
        QuestWorldFixture f = At(questId, accepted: false);
        QuestDefinition quest = f.Current;
        bool finishedStateCounts = quest.Kind is QuestGoalKind.Build or QuestGoalKind.Reach;

        Deed(f, quest);
        f.Quest.Progress.Should().Be(0L, "nothing counts before the quest is taken");
        if (finishedStateCounts)
        {
            // What was built or seen before is read at acceptance; that is tested on its own.
            return;
        }

        f.World.TryAcceptQuest(Conn).Should().Be(OpStatus.Ok);
        f.Quest.Progress.Should().Be(0L);
        Deed(f, quest);
        f.Quest.Progress.Should().Be(1L, "one event, one step");
    }

    [Theory]
    [InlineData("first_fire")]
    [InlineData("deep_forest")]
    [InlineData("iron_seam")]
    public void Accept_AfterTheThingIsAlreadyDone_CountsAtOnce(string questId)
    {
        QuestWorldFixture f = At(questId, accepted: false);
        QuestDefinition quest = f.Current;
        switch (quest.Kind)
        {
            case QuestGoalKind.Build:
                f.Give("wood_log", 4);
                f.Build(StructureKind.Campfire, -2, 0);
                break;
            case QuestGoalKind.Reach:
                f.WalkInto(BiomeKind.AncientForest);
                break;
            case QuestGoalKind.Gather:
                f.Give("iron_ore", quest.Count);
                break;
            case QuestGoalKind.None:
            case QuestGoalKind.Kill:
            case QuestGoalKind.Craft:
            case QuestGoalKind.Sleep:
            case QuestGoalKind.Talk:
            case QuestGoalKind.Fish:
            case QuestGoalKind.Enhance:
            case QuestGoalKind.Boss:
            case QuestGoalKind.TowerFloor:
            case QuestGoalKind.RiftTier:
            case QuestGoalKind.WorldBoss:
            case QuestGoalKind.Socket:
            case QuestGoalKind.Harvest:
            case QuestGoalKind.Tame:
            case QuestGoalKind.Outpost:
            case QuestGoalKind.Treasure:
            case QuestGoalKind.Bounty:
            case QuestGoalKind.SeaChest:
            default:
                throw new InvalidOperationException($"{quest.Kind} has nothing to have done before");
        }

        f.World.TryAcceptQuest(Conn).Should().Be(OpStatus.Ok);

        f.Quest.Progress.Should().Be(quest.Count);
    }

    [Fact]
    public void Kill_OfAnotherMonster_DoesNotCount()
    {
        QuestWorldFixture f = At("first_hunt");

        f.Kill(105);

        f.Quest.Progress.Should().Be(0L);
    }

    [Fact]
    public async Task TurnIn_RepeatedInOneTick_PaysOnce()
    {
        QuestWorldFixture f = Ready("first_hunt");
        long gold = f.Hero.Wallet.Gold;
        ulong power = f.Hero.Power;
        QuestDefinition quest = f.Current;

        ValueTask<Carbon.Abstractions.World.WorldMutationOutcome> first = f.World.SubmitQuestTurnInAsync(Conn, 0UL);
        ValueTask<Carbon.Abstractions.World.WorldMutationOutcome> second = f.World.SubmitQuestTurnInAsync(Conn, 0UL);
        f.Step(2);

        OpStatus[] results = [(await first.ConfigureAwait(true)).Status, (await second.ConfigureAwait(true)).Status];
        results.Should().Equal(OpStatus.Ok, OpStatus.NotFound);
        (f.Hero.Wallet.Gold - gold).Should().Be(quest.Gold);
        (f.Hero.Power - power).Should().Be((ulong)quest.Xp);
        f.Hero.Inventory.CountItem(f.Id("small_health_potion")).Should().Be(2);
    }

    [Fact]
    public void TurnIn_WithAFullBag_ChangesNothingAndSucceedsLater()
    {
        QuestWorldFixture f = Ready("first_hunt");
        f.FillBag("wood_log");
        long gold = f.Hero.Wallet.Gold;
        ulong power = f.Hero.Power;
        CharacterQuest before = f.Quest;

        f.World.TryTurnInQuest(Conn, 0UL).Should().Be(OpStatus.InventoryFull);

        f.Quest.Should().Be(before);
        f.Hero.Wallet.Gold.Should().Be(gold);
        f.Hero.Power.Should().Be(power);
        f.ClearBag();
        f.World.TryTurnInQuest(Conn, 0UL).Should().Be(OpStatus.Ok);
    }

    [Theory]
    [InlineData("free", "Ok slots[3:160x2] gold 25 diamonds 0 wallet 1 bag marked")]
    [InlineData("one", "Ok slots[35:160x2] gold 25 diamonds 0 wallet 1 bag marked")]
    [InlineData("full", "InventoryFull slots[] gold 0 diamonds 0 wallet 0 bag unmarked")]
    [InlineData("cap", "Conflict slots[] gold 0 diamonds 0 wallet 0 bag unmarked")]
    [InlineData("locked", "Forbidden slots[] gold 0 diamonds 0 wallet 0 bag unmarked")]
    public void TurnIn_Table(string bag, string expected)
    {
        QuestWorldFixture f = Ready("first_hunt");
        if (bag == "locked")
        {
            PaymentPicture.Lock(f.World, f.Hero);
        }
        else if (bag == "cap")
        {
            PaymentPicture.FillPurse(f.Hero);
        }
        else if (bag != "free")
        {
            PaymentPicture.LeaveFree(f.Hero, bag == "one" ? 1 : 0);
        }

        PaymentPicture picture = PaymentPicture.Take(f.Hero, f.Sink);

        OpStatus status = f.World.TryTurnInQuest(Conn, 0UL);
        f.Step(1);

        $"{status} {picture.Read()}".Should().Be(expected);
    }

    [Fact]
    public void TurnIn_BeforeTheGoalIsMet_IsRefused()
    {
        QuestWorldFixture f = At("first_hunt");
        f.Kill(101);

        f.World.TryTurnInQuest(Conn, 0UL).Should().Be(OpStatus.Conflict);

        f.Quest.Completed.Should().Be(IndexOf("first_hunt"));
    }

    [Fact]
    public void TurnIn_OfATalkQuest_NeedsItsNpcBeside()
    {
        QuestWorldFixture f = At("meet_elder");

        f.World.TryTurnInQuest(Conn, 0UL).Should().Be(OpStatus.OutOfRange);
        f.World.TryTurnInQuest(Conn, f.SpawnNpc(204)).Should().Be(OpStatus.OutOfRange, "the smith is not the elder");
        ulong elder = f.SpawnNpc(215);
        Vector2 beside = f.Position();
        f.World.Simulation.Entities.SetTransform(f.Hero.Entity, new Transform2D(beside + new Vector2(600f, 0f)));
        f.World.TryTurnInQuest(Conn, elder).Should().Be(OpStatus.OutOfRange, "the elder is too far away");
        f.World.Simulation.Entities.SetTransform(f.Hero.Entity, new Transform2D(beside));
        f.World.TryTurnInQuest(Conn, elder).Should().Be(OpStatus.Ok);
    }

    [Fact]
    public void Elder_StandsInSkyhaven_AndHearsTheTalkQuestOut()
    {
        QuestWorldFixture f = new(
            QuestWorldFixture.NewHero(s_economy, 1, -3, QuestWorldFixture.QuestAt("meet_elder")),
            worldId: "skyhaven");
        ulong elder = f.Sink.Spawns.First(s => s.Snapshot.Kind == EntityKind.Npc && s.Snapshot.ArchetypeId == 215).Snapshot.NetworkId;

        f.World.TryTurnInQuest(Conn, elder).Should().Be(OpStatus.Ok);
    }

    [Fact]
    public void CreativeMode_GivesNoProgressAndNoReward()
    {
        QuestWorldFixture f = At("first_hunt");
        f.World.CreativeModes.SetCreativeLocked(f.Hero, creative: true);

        f.Kill(101);
        f.Quest.Progress.Should().Be(0L);
        f.World.TryTurnInQuest(Conn, 0UL).Should().Be(OpStatus.Forbidden);
        f.Hero.Quest = f.Quest with { Accepted = false };
        f.World.TryAcceptQuest(Conn).Should().Be(OpStatus.Forbidden);
    }

    [Fact]
    public async Task Restart_KeepsTheChainAndNeverPaysAgain()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        AccountStore accounts = database.Accounts;
        CharacterStore characters = database.Characters;
        Guid account = Guid.NewGuid();
        (await accounts.TryCreateAsync(new AccountRecord(account, "quester", "QUESTER", new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false)).ConfigureAwait(true)).Should().BeTrue();
        CharacterRecord hero = QuestWorldFixture.NewHero(s_economy, 0, 0, QuestWorldFixture.QuestAt(2)) with { AccountId = account };
        (await characters.TryCreateAsync(hero).ConfigureAwait(true)).Should().BeTrue();

        QuestWorldFixture first = new(hero, characters: characters, worldRows: stores.WorldRows);
        first.Kill(101);
        first.Kill(101);
        first.World.TryTrackQuest(Conn, tracked: false).Should().Be(OpStatus.Ok);
        await first.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        CharacterRecord saved = (await characters.FindByIdAsync(hero.Id).ConfigureAwait(true))!;
        saved.Quest.Should().Be(QuestWorldFixture.QuestAt(2, progress: 2L, hidden: true));

        QuestWorldFixture second = new(saved, characters: characters, worldRows: stores.WorldRows);
        for (int i = 0; i < 3; i++)
        {
            second.Kill(101);
        }

        second.World.TryTurnInQuest(Conn, 0UL).Should().Be(OpStatus.Ok);
        await second.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        CharacterRecord paid = (await characters.FindByIdAsync(hero.Id).ConfigureAwait(true))!;
        paid.Quest.Should().Be(QuestWorldFixture.QuestAt(3, accepted: false, hidden: true));

        QuestWorldFixture third = new(paid, characters: characters, worldRows: stores.WorldRows);
        third.World.TryTurnInQuest(Conn, 0UL).Should().Be(OpStatus.NotFound);
        third.Hero.Wallet.Gold.Should().Be(paid.Gold);
    }

    [Fact]
    public void Kill_ThatAdvancesAQuest_AllocatesNothing()
    {
        QuestCatalog endless = QuestCatalog.LoadFromJson(
            """{"version":1,"quests":[{"id":"endless","chapter":1,"kind":"Kill","target":"wild_slime","count":1000000,"speaker":"elder","recommendedLevel":1}]}""");
        QuestWorldFixture f = new(quests: endless);
        PlayerState hero = f.Hero;
        Action<PlayerState, PlayerDeed, uint, int> deed = WorldProbe.PlayerDeeds(f.World);
        // Both of the outbound buffer's batches grow to size before the measurement.
        for (int round = 0; round < 2; round++)
        {
            for (int i = 0; i < 512; i++)
            {
                deed(hero, PlayerDeed.Kill, 101U, 1);
            }

            f.Step(1);
        }

        AllocationResult window = AllocationProbe.Measure(256, warmupIterations: 0, _ => deed(hero, PlayerDeed.Kill, 101U, 1));

        hero.Quest.Progress.Should().BeGreaterThan(512L);
        window.Bytes.Should().Be(0L, window.ToString());
    }

    [Fact]
    public void Compile_ShippedChain_NamesOnlyThingsThatExist()
    {
        QuestCatalog chain = QuestCatalog.Embedded;
        QuestRules rules = Compile(chain);

        // Five chapters of five, then five of six (ADR-121 D1).
        chain.Count.Should().Be(55);
        Enumerable.Range(0, chain.Count).Select(i => chain[i].Chapter).Should().Equal(
            Enumerable.Range(0, 25).Select(i => (i / 5) + 1).Concat(Enumerable.Range(0, 30).Select(i => (i / 6) + 6)));
        Enumerable.Range(0, chain.Count).Should().OnlyContain(i => rules.NoticeArgs(i).Length == 1);
        foreach (string language in new[] { "en", "vi" })
        {
            string text = File.ReadAllText(Path.Combine(RepositoryRoot(), "resources", "localization", $"{language}.ini")).ReplaceLineEndings("\n");
            for (int i = 0; i < chain.Count; i++)
            {
                text.Should().Contain($"\n{chain[i].Id}.title = ").And.Contain($"\n{chain[i].Id}.goal = ").And.Contain($"\n{chain[i].Id}.text = ");
            }
        }
    }

    [Theory]
    [InlineData("\"kind\":\"Kill\",\"target\":\"no_such_monster\"")]
    [InlineData("\"kind\":\"Craft\",\"target\":\"no_such_item\"")]
    [InlineData("\"kind\":\"Build\",\"target\":\"NoSuchStructure\"")]
    [InlineData("\"kind\":\"Reach\",\"target\":\"NoSuchBiome\"")]
    [InlineData("\"kind\":\"Talk\",\"target\":\"no_such_npc\"")]
    [InlineData("\"kind\":\"Boss\",\"target\":\"wild_slime\"")]
    [InlineData("\"kind\":\"Sleep\",\"items\":[{\"item\":\"no_such_item\",\"count\":1}]")]
    [InlineData("\"kind\":\"Sleep\",\"target\":\"tent\"")]
    [InlineData("\"kind\":\"Outpost\",\"target\":\"elder\"")]
    [InlineData("\"kind\":\"Sleep\",\"speaker\":\"no_such_npc\"")]
    [InlineData("\"kind\":\"Sleep\",\"speaker\":\"\"")]
    public void Compile_UnknownName_IsRefused(string goal)
    {
        ArgumentNullException.ThrowIfNull(goal);
        QuestCatalog chain = QuestCatalog.LoadFromJson(
            $"{{\"version\":1,\"quests\":[{{\"id\":\"x\",\"chapter\":1,\"recommendedLevel\":1,{Speaker(goal)}{goal}}}]}}");

        Action compile = () => Compile(chain);

        compile.Should().Throw<InvalidDataException>();
    }

    // A speaker the catalog knows, unless the case names its own.
    private static string Speaker(string goal) => goal.Contains("speaker", StringComparison.Ordinal) ? string.Empty : "\"speaker\":\"elder\",";

    [Fact]
    public void Rewards_OfTheFirstFiveChapters_AreWorthAboutThreeHoursOfHunting()
    {
        // Each of them is worth 0.6 hours at its level (ADR-107 D5).
        int[] chapterLevels = [2, 5, 8, 12, 16];
        QuestCatalog chain = QuestCatalog.Embedded;
        double budget = chapterLevels.Sum(level => 0.6d * s_economy.HunterIncome.GoldPerHour(level, level));

        double value = 0d;
        for (int i = 0; i < chain.Count && chain[i].Chapter <= chapterLevels.Length; i++)
        {
            value += chain[i].Gold;
            foreach (QuestRewardItem reward in chain[i].Items)
            {
                value += s_economy.Prices.GetSellPrice(s_economy.ItemRules.ItemCatalog.ResolveId(reward.Item)) * reward.Count;
            }
        }

        value.Should().BeInRange(budget * 0.85d, budget * 1.15d);
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AGENTS.md")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("repository root not found");
    }

    private static QuestRules Compile(QuestCatalog chain) =>
        QuestRules.Compile(chain, CreatureContent.LoadDefault().Catalog, s_economy.ItemRules.ItemCatalog, NpcCatalog.Embedded);

    private static int IndexOf(string questId) =>
        Enumerable.Range(0, QuestCatalog.Embedded.Count).Single(i => QuestCatalog.Embedded[i].Id == questId);

    private static QuestWorldFixture At(string questId, bool accepted = true) =>
        new(quest: QuestWorldFixture.QuestAt(questId, accepted));

    private static QuestWorldFixture Ready(string questId)
    {
        QuestWorldFixture f = At(questId);
        for (int i = 0; i < f.Current.Count; i++)
        {
            f.Kill(101);
        }

        f.ClearBag();
        f.Quest.Progress.Should().Be(f.Current.Count);
        return f;
    }

    // One event of the quest's kind.
    private static void Deed(QuestWorldFixture f, QuestDefinition quest)
    {
        switch (quest.Kind)
        {
            case QuestGoalKind.Kill:
                f.Kill(101);
                break;
            case QuestGoalKind.Boss:
                f.Kill(114);
                break;
            case QuestGoalKind.Craft:
                f.Give("wood_plank", 3);
                f.Give("plant_fiber", 2);
                f.Craft(62).Should().Be(OpStatus.Ok);
                break;
            case QuestGoalKind.Build:
                f.Give("wood_log", 4);
                f.Build(StructureKind.Campfire, -2, 0);
                break;
            case QuestGoalKind.Sleep:
                f.World.Chunks.Buildings.ForcePlaceStructure(f.X - 1, f.Y, StructureKind.WoodBed);
                f.World.TrySetResting(Conn, rest: true).Should().Be(OpStatus.Ok);
                f.World.TrySetResting(Conn, rest: false).Should().Be(OpStatus.Ok);
                break;
            case QuestGoalKind.Fish:
                f.Fish();
                break;
            case QuestGoalKind.Enhance:
                f.World.Chunks.Buildings.ForcePlaceStructure(f.X + 1, f.Y + 1, StructureKind.ForgeAnvil);
                f.Hero.Wallet.TryCredit(CurrencyKind.Gold, 10_000L, CurrencyReason.Quest, 0UL);
                f.Give("stone_chunk", 99);
                f.Give("iron_ingot", 30);
                f.Give("copper_ingot", 30);
                f.Give("wood_plank", 30);
                f.World.TryEnhanceInventoryItem(Conn, 0, 0).Status.Should().Be(OpStatus.Ok);
                break;
            case QuestGoalKind.Reach:
                f.WalkInto(BiomeKind.AncientForest);
                break;
            case QuestGoalKind.None:
            case QuestGoalKind.Gather:
            case QuestGoalKind.Talk:
            case QuestGoalKind.TowerFloor:
            case QuestGoalKind.RiftTier:
            case QuestGoalKind.WorldBoss:
            case QuestGoalKind.Socket:
            case QuestGoalKind.Harvest:
            case QuestGoalKind.Tame:
            case QuestGoalKind.Outpost:
            case QuestGoalKind.Treasure:
            case QuestGoalKind.Bounty:
            case QuestGoalKind.SeaChest:
            default:
                throw new InvalidOperationException($"no single event for {quest.Kind}");
        }

        f.Step(2);
    }
}
