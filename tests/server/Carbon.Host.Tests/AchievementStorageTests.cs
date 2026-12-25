// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Progression.Achievements;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-108: progress through a store that fails or is slow, and the order of what is sent.</summary>
public sealed class AchievementStorageTests
{
    private const ulong First = 1UL;
    private const ulong Second = 2UL;

    [Fact]
    public async Task FailedLoad_NeverOverwritesTheStoredProgress_AndALaterFlushRetries()
    {
        SwitchAchievementStore store = new();
        Guid ann = Guid.NewGuid();
        await store.Inner.UpsertAsync(new CharacterAchievementRecord(ann, "Fished=40;", "fish_1", string.Empty));
        store.LoadFails = true;
        AchievementProbe probe = new(store);
        probe.Ledger.Add(ann, AchievementCounter.Fished, 10U);

        await probe.Storage.FlushAsync();
        (await store.Inner.LoadAsync(ann))!.Counters.Should().Be("Fished=40;");

        store.LoadFails = false;
        (await probe.CountAsync(ann, AchievementCounter.Fished)).Should().Be(50U);
    }

    [Fact]
    public async Task LoadThatFailsTwice_ThenWorks_LosesNoCount()
    {
        SwitchAchievementStore store = new();
        Guid ann = Guid.NewGuid();
        await store.Inner.UpsertAsync(new CharacterAchievementRecord(ann, "Fished=40;", "fish_1", string.Empty));
        store.LoadFails = true;
        AchievementProbe probe = new(store);
        probe.Ledger.Add(ann, AchievementCounter.Fished, 10U);
        await probe.Storage.FlushAsync();
        probe.Ledger.Add(ann, AchievementCounter.Fished, 5U);
        await probe.Storage.FlushAsync();

        store.LoadFails = false;

        (await probe.CountAsync(ann, AchievementCounter.Fished)).Should().Be(55U);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveThatFails_IsSavedByTheNextFlush(bool leftMeanwhile)
    {
        SwitchAchievementStore store = new();
        AchievementProbe probe = new(store);
        Guid ann = Guid.NewGuid();
        probe.Ledger.OnPlayerEntered(First, ann, "Ann", 101UL, power: 0UL);
        probe.Ledger.Add(ann, AchievementCounter.Fished, 3U);
        store.SaveFails = true;
        if (leftMeanwhile)
        {
            probe.Ledger.OnPlayerLeft(First);
        }

        await probe.Storage.FlushAsync();
        (await store.Inner.LoadAsync(ann)).Should().BeNull();
        store.SaveFails = false;
        await probe.Storage.FlushAsync();

        (await store.Inner.LoadAsync(ann))!.Counters.Should().Be("Fished=3;");
        store.Loads.Should().Be(1, "unsaved progress is kept, not read again");
    }

    [Fact]
    public async Task SavedCharacterWhoLeft_IsForgotten_AndLoadedAgainOnReturn()
    {
        SwitchAchievementStore store = new();
        AchievementProbe probe = new(store);
        Guid ann = Guid.NewGuid();
        probe.Ledger.OnPlayerEntered(First, ann, "Ann", 101UL, power: 0UL);
        probe.Ledger.Add(ann, AchievementCounter.Fished, 3U);
        probe.Ledger.OnPlayerLeft(First);
        await probe.Storage.FlushAsync();

        probe.Ledger.OnPlayerEntered(Second, ann, "Ann", 101UL, power: 0UL);

        store.Loads.Should().Be(2);
        probe.Statuses[^1].Counters[(int)AchievementCounter.Fished].Should().Be(3U);
    }

    [Fact]
    public async Task HeroWhoReturns_WhileTheSaveOfTheLastVisitRuns_KeepsBothVisits()
    {
        SwitchAchievementStore store = new();
        AchievementProbe probe = new(store);
        Guid ann = Guid.NewGuid();
        probe.Ledger.OnPlayerEntered(First, ann, "Ann", 101UL, power: 0UL);
        probe.Ledger.Add(ann, AchievementCounter.Fished, 3U);
        probe.Ledger.OnPlayerLeft(First);
        store.SaveGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task flush = probe.Storage.FlushAsync();

        probe.Ledger.OnPlayerEntered(Second, ann, "Ann", 101UL, power: 0UL);
        probe.Ledger.Add(ann, AchievementCounter.Fished);
        store.SaveGate.SetResult();
        await flush.ConfigureAwait(true);

        store.Loads.Should().Be(1);
        probe.Statuses[^1].Connection.Should().Be(Second);
        (await probe.CountAsync(ann, AchievementCounter.Fished)).Should().Be(4U);
    }

    [Fact]
    public async Task FlushThatFinishesTheLastVisit_KeepsTheHeroWhoIsOnlineAgain()
    {
        SwitchAchievementStore store = new();
        AchievementProbe probe = new(store);
        Guid ann = Guid.NewGuid();
        probe.Ledger.OnPlayerEntered(First, ann, "Ann", 101UL, power: 0UL);
        probe.Ledger.Add(ann, AchievementCounter.Fished, 3U);
        probe.Ledger.OnPlayerLeft(First);
        store.SaveGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task flush = probe.Storage.FlushAsync();
        probe.Ledger.OnPlayerEntered(Second, ann, "Ann", 101UL, power: 0UL);
        store.SaveGate.SetResult();
        await flush.ConfigureAwait(true);
        probe.Sent.Clear();

        probe.Ledger.Add(ann, AchievementCounter.MonsterKills, 10U);

        probe.Sent.Should().Equal(
            "notice 2 AchievementEarned kill_10",
            "status 2 reply=False Ok title=");
        store.Loads.Should().Be(1);
    }

    [Fact]
    public async Task SecondConnectionOfOneCharacter_TakesOverFromTheFirst()
    {
        AchievementProbe probe = new();
        Guid ann = Guid.NewGuid();
        probe.Ledger.OnPlayerEntered(First, ann, "Ann", 101UL, power: 0UL);
        probe.Ledger.OnPlayerEntered(Second, ann, "Ann", 101UL, power: 0UL);
        probe.Sent.Clear();

        probe.Ledger.Handle(First, AchievementAction.SelectTitle, string.Empty);
        probe.Ledger.OnPlayerLeft(First);
        probe.Ledger.Add(ann, AchievementCounter.MonsterKills, 10U);
        await probe.Storage.WaitForLoadsAsync();

        probe.Sent.Should().Equal(
            "notice 2 AchievementEarned kill_10",
            "status 2 reply=False Ok title=");
    }

    [Fact]
    public async Task RareAchievement_ReachesTheGuildOnce_AlsoAfterARestart()
    {
        InMemoryAchievementStore store = new();
        AchievementProbe probe = new(store, guild: new OneGuildmate(Second));
        Guid ann = Guid.NewGuid();
        probe.Ledger.OnPlayerEntered(First, ann, "Ann", 101UL, power: 0UL);
        probe.Ledger.Add(ann, AchievementCounter.MonsterKills, 999U);
        probe.Sent.Clear();

        probe.Ledger.Add(ann, AchievementCounter.MonsterKills);
        probe.Ledger.Add(ann, AchievementCounter.MonsterKills);
        await probe.Storage.FlushAsync();
        AchievementProbe restarted = new(store, guild: new OneGuildmate(Second));
        restarted.Ledger.OnPlayerEntered(First, ann, "Ann", 101UL, power: 0UL);
        restarted.Ledger.Add(ann, AchievementCounter.MonsterKills);

        probe.Sent.Should().Equal(
            "notice 1 AchievementEarned kill_1000",
            "notice 2 GuildAchievement Ann,kill_1000",
            "status 1 reply=False Ok title=");
        restarted.Notices.Should().BeEmpty();
    }

    [Fact]
    public async Task SlowLoad_SendsTheTitlesFirst_ThenTheTab_ThenTheTitleToEveryone()
    {
        SwitchAchievementStore store = new();
        Guid ann = Guid.NewGuid();
        await store.Inner.UpsertAsync(new CharacterAchievementRecord(ann, "MonsterKills=1000;", "kill_1000", "slayer"));
        AchievementProbe probe = new(store);
        store.LoadGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        probe.Ledger.OnPlayerEntered(First, ann, "Ann", 101UL, power: 0UL);
        probe.Ledger.Handle(First, AchievementAction.SelectTitle, string.Empty);

        store.LoadGate.SetResult();
        await probe.Storage.WaitForLoadsAsync();

        // The earlier kills were earned with the record, so only the tab and the title are sent.
        probe.Sent.Should().StartWith(
            [
                "titles 1 replace=True =",
                "status 1 reply=True NotReady title=",
                "status 1 reply=False Ok title=slayer",
                "titles 1 replace=False Ann=slayer",
            ]);
    }

    private sealed class OneGuildmate(ulong mate) : IGuildChannel
    {
        public bool TryCollectGuildRecipients(ulong connectionId, List<ulong> output)
        {
            output.Add(mate);
            return true;
        }
    }
}
