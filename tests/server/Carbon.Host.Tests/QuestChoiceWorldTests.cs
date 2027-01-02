// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Progression.Quests;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A hand-in that asks for a choice (ADR-223 D5, D14, D15), in a real world and a real store.</summary>
public sealed class QuestChoiceWorldTests
{
    private const ulong Conn = QuestWorldFixture.Conn;

    private static readonly GameEconomy s_economy =
        GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    // A chain of its own, so the rules are tested apart from where the story asks.
    private static readonly QuestCatalog s_chain = QuestCatalog.LoadFromJson(
        """
        {"version":1,"quests":[
          {"id":"ember","chapter":1,"kind":"Kill","target":"wild_slime","count":1,"speaker":"elder","recommendedLevel":1,
           "choice":"first_ember","gold":40,"xp":500,"items":[{"item":"bread","count":2}]},
          {"id":"after","chapter":1,"kind":"Kill","target":"wild_slime","count":1,"speaker":"elder","recommendedLevel":1,"gold":10,"xp":100},
          {"id":"telling","chapter":1,"kind":"Kill","target":"wild_slime","count":1,"speaker":"elder","recommendedLevel":1,
           "choice":"confession","gold":10,"xp":100}]}
        """);

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)3)]
    [InlineData((byte)255)]
    public void TurnIn_WithAMissingOrUnknownAnswer_PaysNothingAndMovesNothing(byte answer)
    {
        QuestWorldFixture f = Met();
        CharacterQuest before = f.Quest;
        (long gold, ulong power, int[] bag) = Holdings(f);

        f.World.TryTurnInQuest(Conn, 0UL, answer).Should().Be(OpStatus.Invalid);

        f.Quest.Should().Be(before);
        Holdings(f).Should().BeEquivalentTo((gold, power, bag));
    }

    [Fact]
    public async Task TurnIn_WithAnAnswerNobodyAskedFor_PaysNothingAndMovesNothing()
    {
        QuestWorldFixture f = new(quests: s_chain, quest: new CharacterQuest(1, true, 1L, false, "after"));
        CharacterQuest before = f.Quest;
        (long gold, ulong power, int[] bag) = Holdings(f);

        ValueTask<WorldMutationOutcome> turnIn = f.World.SubmitQuestTurnInAsync(Conn, 0UL, answer: 1);
        f.Step(1);

        (await turnIn.ConfigureAwait(true)).Status.Should().Be(OpStatus.Invalid);
        f.Quest.Should().Be(before);
        Holdings(f).Should().BeEquivalentTo((gold, power, bag));
    }

    [Fact]
    public async Task TurnIn_WithAnAnswer_IsSavedWithTheRewardAndNeverChanges()
    {
        using TestDatabase database = TestDatabase.Create();
        CharacterRecord hero;
        {
            CarbonDatabase stores = database.Open();
            Guid account = Guid.NewGuid();
            (await database.Accounts.TryCreateAsync(new AccountRecord(
                account, "chooser", "CHOOSER", new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false)).ConfigureAwait(true))
                .Should().BeTrue();
            hero = QuestWorldFixture.NewHero(s_economy, 0, 0) with { AccountId = account };
            (await database.Characters.TryCreateAsync(hero).ConfigureAwait(true)).Should().BeTrue();

            QuestWorldFixture f = new(hero, quests: s_chain, characters: database.Characters, worldRows: stores.WorldRows);
            f.Kill(101);
            long gold = f.Hero.Wallet.Gold;
            ValueTask<WorldMutationOutcome> turnIn = f.World.SubmitQuestTurnInAsync(Conn, 0UL, answer: 2);
            f.Step(1);
            (await turnIn.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
            f.Hero.Wallet.Gold.Should().Be(gold + 40L);
            f.Sink.QuestStatuses[^1].Quest.Answers.Should().Be(new QuestAnswers(2, 0, 0, 0));
            await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        }

        CarbonDatabase reopened = database.Reopen();
        CharacterRecord saved = (await database.Characters.FindByIdAsync(hero.Id).ConfigureAwait(true))!;
        saved.Quest.Answers.Should().Be(new QuestAnswers(2, 0, 0, 0));
        saved.Quest.Completed.Should().Be(1);

        QuestWorldFixture later = new(saved, quests: s_chain, characters: database.Characters, worldRows: reopened.WorldRows);
        later.World.TryAcceptQuest(Conn).Should().Be(OpStatus.Ok);
        later.Kill(101);
        later.World.TryTurnInQuest(Conn, 0UL, 1).Should().Be(OpStatus.Invalid, "nothing is asked here");
        later.World.TryTurnInQuest(Conn, 0UL).Should().Be(OpStatus.Ok);
        later.World.TryAcceptQuest(Conn).Should().Be(OpStatus.Ok);
        later.Kill(101);
        later.World.TryTurnInQuest(Conn, 0UL, 1).Should().Be(OpStatus.Ok);

        later.Quest.Answers.Should().Be(new QuestAnswers(2, 1, 0, 0), "the first answer stays beside the second");
    }

    [Fact]
    public void TurnIn_OfAChoiceAlreadyMade_AsksNothingAndKeepsTheAnswer()
    {
        CharacterQuest answered = new(0, true, 1L, false, "ember") { Answers = new QuestAnswers(1, 0, 0, 0) };
        QuestWorldFixture f = new(quests: s_chain, quest: answered);

        f.World.TryTurnInQuest(Conn, 0UL, 2).Should().Be(OpStatus.Invalid);
        f.World.TryTurnInQuest(Conn, 0UL).Should().Be(OpStatus.Ok);

        f.Quest.Answers.FirstEmber.Should().Be(1);
    }

    private static QuestWorldFixture Met()
    {
        QuestWorldFixture f = new(quests: s_chain);
        f.Kill(101);
        f.Quest.Progress.Should().Be(1L);
        return f;
    }

    private static (long Gold, ulong Power, int[] Bag) Holdings(QuestWorldFixture f) =>
        (f.Hero.Wallet.Gold, f.Hero.Power, [.. f.Hero.Inventory.Slots.ToArray().Select(s => s.Quantity)]);
}
