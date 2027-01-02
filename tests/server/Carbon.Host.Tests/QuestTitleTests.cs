// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Contracts.Adventures.Achievements;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Progression.Quests;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-223 D6: the last answer of the story earns the title of its road, and never the other one.</summary>
public sealed class QuestTitleTests
{
    private const ulong Conn = QuestWorldFixture.Conn;
    private const ushort Elder = 215;

    private static readonly GameEconomy s_economy =
        GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    [Theory]
    [InlineData((byte)1, "fire_keeper", "fire_returner", "story_keeper")]
    [InlineData((byte)2, "fire_returner", "fire_keeper", "story_returner")]
    public async Task LastHandIn_EarnsTheTitleOfItsAnswer_AndItIsStillThereAfterTheStoreIsOpenedAgain(
        byte answer, string earned, string refused, string achievement)
    {
        using TestDatabase database = TestDatabase.Create();
        CharacterRecord hero;
        {
            CarbonDatabase stores = database.Open();
            Guid account = Guid.NewGuid();
            (await database.Accounts.TryCreateAsync(new AccountRecord(
                account, "teller", "TELLER", new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false)).ConfigureAwait(true))
                .Should().BeTrue();
            hero = QuestWorldFixture.NewHero(s_economy, 0, 0, QuestWorldFixture.QuestAt("storm_elder")) with { AccountId = account };
            (await database.Characters.TryCreateAsync(hero).ConfigureAwait(true)).Should().BeTrue();

            AchievementProbe probe = new(stores.Achievements);
            QuestWorldFixture f = new(hero, characters: database.Characters, worldRows: stores.WorldRows);
            f.World.Shared.Achievements.Set(probe.Ledger);
            probe.Ledger.OnPlayerEntered(Conn, hero.Id, hero.Name, 1UL);
            await probe.Storage.WaitForLoadsAsync().ConfigureAwait(true);
            ulong elder = f.SpawnNpc(Elder);
            f.Step(2);

            f.World.TryTurnInQuest(Conn, elder).Should().Be(OpStatus.Invalid, "the story asks for an answer");
            Select(probe, earned).Should().Be(AchievementResult.NotEarned, "nothing is earned before the end");

            f.World.TryTurnInQuest(Conn, elder, answer).Should().Be(OpStatus.Ok);

            Select(probe, refused).Should().Be(AchievementResult.NotEarned);
            Select(probe, earned).Should().Be(AchievementResult.Ok);
            await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            await probe.Storage.FlushAsync().ConfigureAwait(true);
        }

        CarbonDatabase reopened = database.Reopen();
        (await database.Characters.FindByIdAsync(hero.Id).ConfigureAwait(true))!.Quest.Answers.Of(QuestChoice.RootFire).Should().Be(answer);
        AchievementProbe later = new(reopened.Achievements);
        later.Ledger.OnPlayerEntered(Conn, hero.Id, hero.Name, 1UL);
        await later.Storage.WaitForLoadsAsync().ConfigureAwait(true);

        later.Ledger.Refresh(Conn);
        later.Statuses[^1].Earned.Should().Contain(achievement);
        later.Statuses[^1].Title.Should().Be(earned);
        Select(later, refused).Should().Be(AchievementResult.NotEarned);
        Select(later, earned).Should().Be(AchievementResult.Ok);
    }

    private static AchievementResult Select(AchievementProbe probe, string title)
    {
        probe.Ledger.SelectTitle(Conn, title);
        return probe.Statuses[^1].Result;
    }
}
