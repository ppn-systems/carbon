// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Application.Achievements;
using Carbon.Contracts.Social;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Progression.Achievements;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-108: earning, backfill, titles, saving and the cost of counting.</summary>
public sealed class AchievementLedgerTests
{
    private const ulong Ann = 1UL;
    private const ulong Bob = 2UL;
    private static readonly AchievementCatalog s_catalog = AchievementCatalog.Embedded;

    public static TheoryData<string> Ids
    {
        get
        {
            TheoryData<string> data = [];
            foreach (AchievementDefinition definition in AchievementCatalog.Embedded.Achievements)
            {
                data.Add(definition.Id);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void EveryAchievement_IsEarnedAtItsGoal_AndNotBefore(string id)
    {
        AchievementDefinition definition = s_catalog.Achievements[s_catalog.IndexOf(id)];
        AchievementProbe probe = new();
        Guid character = Guid.NewGuid();
        probe.Ledger.OnPlayerEntered(Ann, character, "Ann", 101UL, power: 0UL);

        probe.Ledger.Reach(character, definition.Counter, definition.Goal - 1U);
        probe.Notices.Should().NotContain(n => n.Args.Contains(id));
        probe.Ledger.Add(character, definition.Counter);

        probe.Notices.Should().ContainSingle(n => n.Kind == SystemNoticeKind.AchievementEarned && n.Args[0] == id);
        probe.Statuses[^1].Earned.Should().Contain(id);
    }

    [Fact]
    public async Task ExistingCharacter_GetsWhatItAlreadyEarned_OnceAndWithoutBanners()
    {
        InMemoryAchievementStore store = new();
        FixedHistory history = new(AchievementCounter.MonsterKills, 500U);
        Guid character = Guid.NewGuid();
        AchievementProbe first = new(store, history);

        first.Ledger.OnPlayerEntered(Ann, character, "Ann", 101UL, power: 2_500UL);
        await first.Ledger.FlushAsync();

        first.Notices.Should().BeEmpty("forty banners at login is the wrong result");
        first.Statuses[^1].Earned.Should().Contain(["kill_10", "kill_100", "stage_20"]).And.NotContain("kill_1000");

        AchievementProbe restarted = new(store, history);
        restarted.Ledger.OnPlayerEntered(Ann, character, "Ann", 101UL, power: 2_500UL);
        await restarted.Ledger.WaitForLoadsAsync();

        history.Reads.Should().Be(1, "a saved character is never filled in again");
        restarted.Notices.Should().BeEmpty();
        restarted.Statuses[^1].Earned.Should().Contain("kill_100");
    }

    [Fact]
    public async Task ExistingCharacter_FirstLoadedInCreativeMode_KeepsItsHistory()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-achievements-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={path}");
            await new SqliteSchemaMigrator(factory).MigrateAsync();
            SqliteAchievementStore store = new(factory);
            Guid ann = Guid.NewGuid();
            AchievementProbe probe = new(store, new FixedHistory(AchievementCounter.MonsterKills, 500U));

            probe.Ledger.SetCreative(ann, creative: true);
            probe.Ledger.OnPlayerEntered(Ann, ann, "Ann", 101UL, power: 0UL);
            await probe.Ledger.WaitForLoadsAsync();
            probe.Ledger.SetCreative(ann, creative: false);
            probe.Ledger.Add(ann, AchievementCounter.MonsterKills);
            await probe.Ledger.FlushAsync();

            CharacterAchievementRecord? record = await store.LoadAsync(ann);
            record!.Counters.Should().Contain("MonsterKills=501;");
            record.Earned.Should().Contain("kill_100");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public void Seed_OnAnAlreadyLoadedCharacter_IsPushedWithoutABanner()
    {
        AchievementProbe probe = new();
        Guid ann = Guid.NewGuid();
        probe.Ledger.OnPlayerEntered(Ann, ann, "Ann", 101UL, power: 0UL);

        probe.Ledger.Seed(ann, AchievementCounter.Friends, 1U);

        probe.Statuses[^1].Earned.Should().Contain("friend_1");
        probe.Notices.Should().BeEmpty();
    }

    [Fact]
    public void Title_CanOnlyBeChosenWhenEarned_AndOthersSeeItAtOnceAndOnArrival()
    {
        AchievementProbe probe = new();
        Guid ann = Guid.NewGuid();
        probe.Ledger.OnPlayerEntered(Ann, ann, "Ann", 101UL);
        probe.Ledger.OnPlayerEntered(Bob, Guid.NewGuid(), "Bob", 102UL);

        probe.Ledger.Handle(Ann, AchievementAction.SelectTitle, "slayer");

        probe.Statuses[^1].Result.Should().Be(AchievementResult.NotEarned);
        probe.Statuses[^1].Title.Should().BeEmpty();
        probe.Titles.Should().NotContain(t => t.Titles.Contains("slayer"));

        probe.Ledger.Add(ann, AchievementCounter.MonsterKills, 1_000U);
        probe.Ledger.Handle(Ann, AchievementAction.SelectTitle, "slayer");

        probe.Statuses[^1].Result.Should().Be(AchievementResult.Ok);
        (ulong[] to, _, string[] names, string[] titles) = probe.Titles[^1];
        to.Should().Contain([Ann, Bob]);
        names.Should().Equal("Ann");
        titles.Should().Equal("slayer");

        probe.Ledger.OnPlayerEntered(3UL, Guid.NewGuid(), "Cid", 103UL);
        probe.Titles.Should().Contain(t => t.Replace && t.Connections.SequenceEqual(new[] { 3UL }) && t.Names.Contains("Ann") && t.Titles.Contains("slayer"));
    }

    [Fact]
    public async Task RareAchievement_IsToldToTheGuild()
    {
        InMemoryAchievementStore store = new();
        AchievementProbe probe = new();
        AchievementLedger ledger = new(s_catalog, store, probe, probe, static _ => 0, guild: new BothInOneGuild());
        Guid ann = Guid.NewGuid();
        ledger.OnPlayerEntered(Ann, ann, "Ann", 101UL);
        await ledger.WaitForLoadsAsync();

        ledger.Add(ann, AchievementCounter.MonsterKills, 1_000U);

        probe.Notices.Should().ContainSingle(n => n.Connection == Bob && n.Kind == SystemNoticeKind.GuildAchievement)
            .Which.Args.Should().Equal("Ann", "kill_1000");
    }

    [Fact]
    public async Task Progress_IsKept_WhenThePlayerLeavesBeforeTheSave()
    {
        InMemoryAchievementStore store = new();
        AchievementProbe probe = new(store);
        Guid ann = Guid.NewGuid();
        probe.Ledger.OnPlayerEntered(Ann, ann, "Ann", 101UL);
        probe.Ledger.Add(ann, AchievementCounter.Fished, 3U);

        probe.Ledger.OnPlayerLeft(Ann);
        probe.Ledger.Add(ann, AchievementCounter.Fished);

        (await probe.CountAsync(ann, AchievementCounter.Fished)).Should().Be(4U);
        AchievementProbe restarted = new(store);
        restarted.Ledger.Add(ann, AchievementCounter.Fished);
        (await restarted.CountAsync(ann, AchievementCounter.Fished)).Should().Be(5U);
    }

    [Fact]
    public async Task FailedLoad_NeverOverwritesTheStoredProgress_AndALaterFlushRetries()
    {
        FailingStore store = new();
        Guid ann = Guid.NewGuid();
        await store.Inner.UpsertAsync(new CharacterAchievementRecord(ann, "Fished=40;", "fish_1", string.Empty));
        store.Fails = true;
        AchievementProbe probe = new(store);
        probe.Ledger.Add(ann, AchievementCounter.Fished, 10U);

        await probe.Ledger.FlushAsync();
        (await store.Inner.LoadAsync(ann))!.Counters.Should().Be("Fished=40;");

        store.Fails = false;
        (await probe.CountAsync(ann, AchievementCounter.Fished)).Should().Be(50U);
    }

    [Fact]
    public async Task SqliteStore_RoundTripsAndReplaces()
    {
        string path = Path.Combine(Path.GetTempPath(), $"carbon-achievements-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={path}");
            await new SqliteSchemaMigrator(factory).MigrateAsync();
            SqliteAchievementStore store = new(factory);
            Guid character = Guid.NewGuid();

            (await store.LoadAsync(character)).Should().BeNull();
            await store.UpsertAsync(new CharacterAchievementRecord(character, "Fished=1;", "fish_1", string.Empty));
            CharacterAchievementRecord latest = new(character, "Fished=250;", "fish_1;fish_250", "angler");
            await store.UpsertAsync(latest);

            (await store.LoadAsync(character)).Should().Be(latest);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public void Counting_AllocatesNothing_UntilSomethingIsEarned()
    {
        AchievementProbe probe = new();
        Guid ann = Guid.NewGuid();
        probe.Ledger.OnPlayerEntered(Ann, ann, "Ann", 101UL);
        probe.Ledger.Add(ann, AchievementCounter.Harvested, 60U);

        AllocationResult result = AllocationProbe.Measure(200, 100, _ => probe.Ledger.Add(ann, AchievementCounter.Harvested));

        result.Bytes.Should().Be(0L, result.ToString());
    }

    private sealed class FixedHistory(AchievementCounter counter, uint value) : IAchievementHistory
    {
        public int Reads { get; private set; }

        public Task<uint[]> ReadAsync(Guid characterId)
        {
            this.Reads++;
            uint[] counters = new uint[AchievementCatalog.CounterCount];
            counters[(int)counter] = value;
            return Task.FromResult(counters);
        }
    }

    private sealed class BothInOneGuild : IGuildChannel
    {
        public bool TryCollectGuildRecipients(ulong connectionId, List<ulong> output)
        {
            output.AddRange([Ann, Bob]);
            return true;
        }
    }

    private sealed class FailingStore : IAchievementStore
    {
        public InMemoryAchievementStore Inner { get; } = new();

        public bool Fails { get; set; }

        public Task<CharacterAchievementRecord?> LoadAsync(Guid characterId, CancellationToken ct = default) =>
            this.Fails ? Task.FromException<CharacterAchievementRecord?>(new IOException("down")) : this.Inner.LoadAsync(characterId, ct);

        public Task UpsertAsync(CharacterAchievementRecord record, CancellationToken ct = default) => this.Inner.UpsertAsync(record, ct);
    }
}
