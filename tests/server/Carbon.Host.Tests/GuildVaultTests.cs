// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS.Components;
using Carbon.Maps.Biomes;
using Carbon.Application.World.Players;
using System.Numerics;
using Carbon.Economy.Vault;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World.PlayerTrade;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The guild vault end to end on SQLite (ADR-085).</summary>
public sealed class GuildVaultTests
{
    private const ulong Ann = 1UL;
    private const ulong Bob = 2UL;
    private const ulong Cid = 3UL;

    [Theory]
    [OnEachProvider]
    public async Task Withdraw_AMember_WaitsADay_ThenTakesFiveStacksPerDay_AcrossARestart(DatabaseProvider provider)
    {
        TestDatabase database;
        ManualClock clock = new(GuildVaultFixture.ClockStart);
        Guid bobId;
        using GuildVaultFixture first = await GuildVaultFixture.CreateAsync(provider, time: clock).ConfigureAwait(true);
        {
            database = first.Database;
            await first.JoinWorldAsync(Ann, "Ann", 0L, Stacks(first, 7)).ConfigureAwait(true);
            bobId = (await first.JoinWorldAsync(Bob, "Bob").ConfigureAwait(true)).Id;
            await first.FoundAsync(Ann, (Bob, "Bob")).ConfigureAwait(true);
            for (int i = 0; i < 7; i++)
            {
                (await first.SendAsync(Ann, GuildVaultAction.Deposit, vaultSlot: i, bagSlot: i).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.Ok);
            }

            clock.Now = clock.Now.AddHours(24).AddSeconds(-1);
            (await first.SendAsync(Bob, GuildVaultAction.Withdraw, vaultSlot: 0).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.JoinedTooRecently);
            first.Bag(Bob).Should().BeEmpty();

            clock.Now = clock.Now.AddSeconds(1);
            for (int i = 0; i < 5; i++)
            {
                GuildVaultView taken = await first.SendAsync(Bob, GuildVaultAction.Withdraw, vaultSlot: i).ConfigureAwait(true);
                taken.Result.Should().Be(GuildVaultResult.Ok);
                taken.WithdrawalsLeft.Should().Be((byte)(4 - i));
            }

            (await first.SendAsync(Bob, GuildVaultAction.Withdraw, vaultSlot: 5).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.DailyLimit);
            // Officers and the leader have no limit.
            (await first.SendAsync(Ann, GuildVaultAction.Withdraw, vaultSlot: 6).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.Ok);
            await first.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        }

        using GuildVaultFixture second = await GuildVaultFixture.CreateAsync(provider, database, clock).ConfigureAwait(true);
        second.Enter(Bob, (await second.Stores.Characters.FindByIdAsync(bobId).ConfigureAwait(true))!);
        second.Step(4);
        second.Bag(Bob).Values.Sum(s => s.Quantity).Should().Be(5);
        (await second.SendAsync(Bob, GuildVaultAction.Withdraw, vaultSlot: 5).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.DailyLimit);

        clock.Now = clock.Now.AddDays(1);
        (await second.SendAsync(Bob, GuildVaultAction.Withdraw, vaultSlot: 5).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.Ok);
    }

    [Theory]
    [OnEachProvider]
    public async Task Withdraw_AfterLeavingAndRejoiningTheSameDay_KeepsTheDailyCount(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        f.Config.MemberWithdrawWaitHours = 1;
        await f.JoinWorldAsync(Ann, "Ann", 0L, Stacks(f, 6)).ConfigureAwait(true);
        await f.JoinWorldAsync(Bob, "Bob").ConfigureAwait(true);
        await f.FoundAsync(Ann, (Bob, "Bob")).ConfigureAwait(true);
        for (int i = 0; i < 6; i++)
        {
            await f.SendAsync(Ann, GuildVaultAction.Deposit, vaultSlot: i, bagSlot: i).ConfigureAwait(true);
        }

        f.Time.Now = f.Time.Now.AddHours(2);
        for (int i = 0; i < 5; i++)
        {
            (await f.SendAsync(Bob, GuildVaultAction.Withdraw, vaultSlot: i).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.Ok);
        }

        await f.Social.Requests.GuildAsync(Bob, GuildAction.Leave, null).ConfigureAwait(true);
        await f.InviteAsync(Ann, Bob, "Bob").ConfigureAwait(true);
        (await f.SendAsync(Bob, GuildVaultAction.Withdraw, vaultSlot: 5).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.JoinedTooRecently);

        f.Time.Now = f.Time.Now.AddHours(2);
        (await f.SendAsync(Bob, GuildVaultAction.Withdraw, vaultSlot: 5).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.DailyLimit);
    }

    [Theory]
    [OnEachProvider]
    public async Task Kick_WithTheWindowOpen_EndsTheRightToUseItAtOnce_AndStopsThePushes(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        await f.JoinWorldAsync(Ann, "Ann", 0L, Stacks(f, 2)).ConfigureAwait(true);
        await f.JoinWorldAsync(Bob, "Bob", 500L, Stacks(f, 1)).ConfigureAwait(true);
        await f.FoundAsync(Ann, (Bob, "Bob")).ConfigureAwait(true);
        await f.SendAsync(Ann, GuildVaultAction.Deposit, bagSlot: 0).ConfigureAwait(true);
        (await f.SendAsync(Bob, GuildVaultAction.Open).ConfigureAwait(true)).Slots.Should().ContainSingle();

        await f.Social.Requests.GuildAsync(Ann, GuildAction.Kick, "Bob").ConfigureAwait(true);
        int before = f.Sink.Statuses.Count(s => s.Connection == Bob);

        foreach (GuildVaultAction action in new[] { GuildVaultAction.Deposit, GuildVaultAction.Withdraw, GuildVaultAction.Donate, GuildVaultAction.Open })
        {
            GuildVaultView refused = await f.SendAsync(Bob, action, vaultSlot: 0, bagSlot: 0, gold: 10L).ConfigureAwait(true);
            refused.Result.Should().Be(GuildVaultResult.NotInGuild);
            refused.Slots.Should().BeEmpty();
        }

        await f.SendAsync(Ann, GuildVaultAction.Deposit, bagSlot: 1).ConfigureAwait(true);
        f.Sink.Statuses.Count(s => s.Connection == Bob).Should().Be(before + 4);
        f.Gold(Bob).Should().Be(500L);
        f.Bag(Bob).Should().ContainSingle();
    }

    [Theory]
    [OnEachProvider]
    public async Task Deposit_WhenOneViewersCountCannotBeRead_StillTellsTheOthers_AndNeverRefusesTheActor(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        await f.JoinWorldAsync(Ann, "Ann", 0L, Stacks(f, 1)).ConfigureAwait(true);
        CharacterRecord bob = await f.JoinWorldAsync(Bob, "Bob").ConfigureAwait(true);
        await f.JoinWorldAsync(Cid, "Cid").ConfigureAwait(true);
        await f.FoundAsync(Ann, (Bob, "Bob"), (Cid, "Cid")).ConfigureAwait(true);
        await f.SendAsync(Bob, GuildVaultAction.Open).ConfigureAwait(true);
        await f.SendAsync(Cid, GuildVaultAction.Open).ConfigureAwait(true);
        f.Vault.FailCountOf = bob.Id;
        int answered = f.Sink.Statuses.Count(s => s.Connection == Ann);

        await f.SendAsync(Ann, GuildVaultAction.Deposit, bagSlot: 0).ConfigureAwait(true);

        f.Sink.Statuses.Where(s => s.Connection == Ann).Skip(answered).Should().ContainSingle()
            .Which.View.Result.Should().Be(GuildVaultResult.Ok);
        f.Sink.Last(Cid).Slots.Should().ContainSingle();
    }

    [Theory]
    [OnEachProvider]
    public async Task Open_WhenTheLogCannotBeRead_IsStillAnsweredOk(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        await f.JoinWorldAsync(Ann, "Ann").ConfigureAwait(true);
        await f.FoundAsync(Ann).ConfigureAwait(true);
        f.Vault.FailLogReads = true;

        GuildVaultView view = await f.SendAsync(Ann, GuildVaultAction.Open).ConfigureAwait(true);

        view.Result.Should().Be(GuildVaultResult.Ok);
        f.Sink.Statuses.Should().ContainSingle(s => s.Connection == Ann);
    }

    [Theory]
    [OnEachProvider]
    public async Task DisbandAndLastLeave_WithItemsInTheVault_AreRefused_UntilItIsEmpty(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        await f.JoinWorldAsync(Ann, "Ann", 0L, Stacks(f, 1)).ConfigureAwait(true);
        await f.FoundAsync(Ann).ConfigureAwait(true);
        await f.SendAsync(Ann, GuildVaultAction.Deposit, bagSlot: 0).ConfigureAwait(true);

        foreach (GuildAction action in new[] { GuildAction.Disband, GuildAction.Leave })
        {
            f.Lines.Sent.Clear();
            await f.Social.Requests.GuildAsync(Ann, action, null).ConfigureAwait(true);
            f.Lines.Sent.Should().Equal((Ann, SystemNoticeKind.GuildVaultNotEmpty));
            f.Social.GuildCount.Should().Be(1);
        }

        await f.SendAsync(Ann, GuildVaultAction.Withdraw, vaultSlot: 0).ConfigureAwait(true);
        await f.Social.Requests.GuildAsync(Ann, GuildAction.Leave, null).ConfigureAwait(true);
        f.Social.GuildCount.Should().Be(0);
    }

    public static TheoryData<DatabaseProvider, GuildVaultAction, string, string> CommitSteps()
    {
        (GuildVaultAction Action, string Write, string Table)[] steps =
        [
            (GuildVaultAction.Deposit, "UPDATE", "characters"),
            (GuildVaultAction.Deposit, "INSERT", "guild_vault_slots"),
            (GuildVaultAction.Deposit, "UPDATE", "guilds"),
            (GuildVaultAction.Deposit, "INSERT", "guild_vault_log"),
            (GuildVaultAction.Deposit, "DELETE", "guild_vault_log"),
            (GuildVaultAction.Withdraw, "UPDATE", "characters"),
            (GuildVaultAction.Withdraw, "DELETE", "guild_vault_slots"),
            (GuildVaultAction.Withdraw, "UPDATE", "guilds"),
            (GuildVaultAction.Withdraw, "INSERT", "guild_vault_log"),
            (GuildVaultAction.Donate, "UPDATE", "characters"),
            (GuildVaultAction.Donate, "UPDATE", "guilds"),
            (GuildVaultAction.Donate, "INSERT", "guild_vault_log"),
        ];
        TheoryData<DatabaseProvider, GuildVaultAction, string, string> data = new();
        foreach (DatabaseProvider provider in TestDatabase.Enabled)
        {
            foreach ((GuildVaultAction action, string write, string table) in steps)
            {
                data.Add(provider, action, write, table);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(CommitSteps))]
    public async Task Commit_FailingAtAnyStep_LeavesBagWalletAndVaultAsBefore(
        DatabaseProvider provider, GuildVaultAction action, string write, string table)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        Guid ann = (await f.JoinWorldAsync(Ann, "Ann", 500L, Stacks(f, 2)).ConfigureAwait(true)).Id;
        await f.FoundAsync(Ann).ConfigureAwait(true);
        await f.SendAsync(Ann, GuildVaultAction.Deposit, vaultSlot: 0, bagSlot: 0).ConfigureAwait(true);
        // A full log, so the next commit also trims it.
        string operationId = provider == DatabaseProvider.Sqlite ? "'op' || i" : "gen_random_uuid()";
        await f.ExecuteSqlAsync($"""
            WITH RECURSIVE n(i) AS (SELECT 2 UNION ALL SELECT i + 1 FROM n WHERE i < 101)
            INSERT INTO guild_vault_log SELECT {operationId}, guild_id, i, character_id, 'x', 1, 1, 1, 0 FROM n, guild_vault_log WHERE seq = 1;
            """).ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        await f.Database.BreakAsync(table, write).ConfigureAwait(true);

        GuildVaultView reply = await f.SendAsync(Ann, action, vaultSlot: action == GuildVaultAction.Deposit ? 1 : 0, bagSlot: action == GuildVaultAction.Deposit ? 1 : ushort.MaxValue, gold: 200L)
            .ConfigureAwait(true);
        await f.Database.RepairAsync(table).ConfigureAwait(true);
        f.Step(2);

        reply.Result.Should().Be(GuildVaultResult.StorageFailed);
        f.Bag(Ann).Should().ContainSingle().Which.Key.Should().Be(1);
        f.Gold(Ann).Should().Be(500L);

        // The restart view: what the database holds, before and after a later flush.
        await AssertSavedUnchangedAsync().ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        await AssertSavedUnchangedAsync().ConfigureAwait(true);

        async Task AssertSavedUnchangedAsync()
        {
            (Dictionary<int, ItemSlot> bag, long gold) = await f.SavedAsync(ann).ConfigureAwait(true);
            bag.Should().ContainSingle().Which.Key.Should().Be(1);
            gold.Should().Be(500L);
            GuildVaultRecord vault = await f.SavedVaultAsync().ConfigureAwait(true);
            vault.Donated.Should().Be(0L);
            vault.Slots.Should().ContainSingle().Which.Slot.Should().Be(0);
        }
    }

    [Theory]
    [OnEachProvider]
    public async Task Commit_WhoseAnswerIsLost_IsFoundInTheDatabase_AndCounts(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        Guid ann = (await f.JoinWorldAsync(Ann, "Ann", 0L, Stacks(f, 1)).ConfigureAwait(true)).Id;
        await f.FoundAsync(Ann).ConfigureAwait(true);
        f.Vault.LoseTheAnswer = true;

        (await f.SendAsync(Ann, GuildVaultAction.Deposit, bagSlot: 0).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.Ok);

        f.Bag(Ann).Should().BeEmpty();
        (await f.SavedAsync(ann).ConfigureAwait(true)).Bag.Should().BeEmpty();
        (await f.SavedVaultAsync().ConfigureAwait(true)).Slots.Should().ContainSingle();
    }

    [Theory]
    [OnEachProvider]
    public async Task OlderSaveInFlight_IsWaitedFor_SoItCannotBringBackTheOldBag(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        Guid ann = (await f.JoinWorldAsync(Ann, "Ann", 0L, Stacks(f, 2)).ConfigureAwait(true)).Id;
        await f.FoundAsync(Ann).ConfigureAwait(true);
        f.World.DefaultWorld.MarkPlayerDirtyForTransfer(Ann);
        (Task entered, TaskCompletionSource release) = f.Characters.HoldNextSave();
        Task flush = f.World.FlushDirtyPersistenceAsync();
        await entered.ConfigureAwait(true);

        Task deposit = f.Start(Ann, GuildVaultAction.Deposit, bagSlot: 0);
        for (int i = 0; i < 50; i++)
        {
            f.Step(1);
            await Task.Delay(2).ConfigureAwait(true);
        }

        deposit.IsCompleted.Should().BeFalse("the commit must wait for the older save");
        release.SetResult();
        await flush.ConfigureAwait(true);
        await f.PumpAsync(deposit).ConfigureAwait(true);

        (await f.SavedAsync(ann).ConfigureAwait(true)).Bag.Keys.Should().Equal(1);
    }

    [Theory]
    [OnEachProvider]
    public async Task FlushAndLogout_WhileAWithdrawCommits_NeverSaveTheBagWithoutTheStack(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        Guid ann = (await f.JoinWorldAsync(Ann, "Ann", 0L, Stacks(f, 1)).ConfigureAwait(true)).Id;
        await f.FoundAsync(Ann).ConfigureAwait(true);
        await f.SendAsync(Ann, GuildVaultAction.Deposit, bagSlot: 0).ConfigureAwait(true);
        (Task entered, TaskCompletionSource release) = f.Vault.HoldNextCommit();

        Task withdraw = f.Start(Ann, GuildVaultAction.Withdraw, vaultSlot: 0);
        await f.UntilAsync(entered).ConfigureAwait(true);
        f.World.DefaultWorld.TrySnapshotAndLeaveForTransfer(Ann, out _, out _, out _).Should().BeFalse("a transfer waits for the commit");
        f.World.LeaveWorld(Ann);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        release.SetResult();
        await f.PumpAsync(withdraw).ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        (await f.SavedAsync(ann).ConfigureAwait(true)).Bag.Should().ContainSingle();
        (await f.SavedVaultAsync().ConfigureAwait(true)).Slots.Should().BeEmpty();
    }

    [Theory]
    [OnEachProvider]
    public async Task FlushAndLogout_WhileADepositFails_GiveTheStackBackToTheLeaver(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        Guid ann = (await f.JoinWorldAsync(Ann, "Ann", 0L, Stacks(f, 1)).ConfigureAwait(true)).Id;
        await f.FoundAsync(Ann).ConfigureAwait(true);
        await f.Database.BreakAsync("guild_vault_log", "INSERT").ConfigureAwait(true);
        (Task entered, TaskCompletionSource release) = f.Vault.HoldNextCommit();

        Task deposit = f.Start(Ann, GuildVaultAction.Deposit, bagSlot: 0);
        await f.UntilAsync(entered).ConfigureAwait(true);
        f.World.LeaveWorld(Ann);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        release.SetResult();
        await f.PumpAsync(deposit).ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        (await f.SavedAsync(ann).ConfigureAwait(true)).Bag.Should().ContainSingle();
    }

    [Theory]
    [OnEachProvider]
    public async Task TwoMembers_TakingTheSameSlotFromTwoWorlds_GetItOnce(DatabaseProvider provider)
    {
        WorldDirectory? second = null;
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(
            provider,
            vaultWorld: fixture =>
            {
                second = fixture.NewDirectory();
                return new TwoWorlds(fixture.World, second);
            }).ConfigureAwait(true);
        await second!.InitializeAllFromStoreAsync().ConfigureAwait(true);
        await f.JoinWorldAsync(Ann, "Ann", 0L, Stacks(f, 1)).ConfigureAwait(true);
        f.Enter(Cid, await f.CreateCharacterAsync(Guid.NewGuid(), "Cid", 0L).ConfigureAwait(true), second);
        second.StepFixedTick();
        await f.FoundAsync(Ann, (Cid, "Cid")).ConfigureAwait(true);
        await f.Social.Requests.GuildAsync(Ann, GuildAction.Promote, "Cid").ConfigureAwait(true);
        await f.SendAsync(Ann, GuildVaultAction.Deposit, bagSlot: 0, other: second).ConfigureAwait(true);

        Task mine = f.Start(Ann, GuildVaultAction.Withdraw, vaultSlot: 0);
        Task theirs = f.Start(Cid, GuildVaultAction.Withdraw, vaultSlot: 0);
        await f.PumpAsync(Task.WhenAll(mine, theirs), second).ConfigureAwait(true);

        new[] { f.Sink.Last(Ann).Result, f.Sink.Last(Cid).Result }.Should().BeEquivalentTo([GuildVaultResult.Ok, GuildVaultResult.SlotChanged]);
        List<(ushort SlotIndex, ItemSlot Slot)> other = [];
        second.TryGetInventorySnapshot(Cid, other).Should().BeTrue();
        (f.Bag(Ann).Values.Sum(s => s.Quantity) + other.Where(s => !s.Slot.IsEmpty).Sum(s => s.Slot.Quantity)).Should().Be(1);
    }

    [Theory]
    [OnEachProvider]
    public async Task DepositRestartWithdraw_KeepsEveryFieldOfTheItem_AndFreshnessDoesNotRun(DatabaseProvider provider)
    {
        ManualClock clock = new(GuildVaultFixture.ClockStart);
        Guid ann;
        ItemSlot sword;
        ItemSlot food;
        using GuildVaultFixture first = await GuildVaultFixture.CreateAsync(provider, time: clock).ConfigureAwait(true);
        {
            sword = new ItemSlot(first.Sword, 1, 444555UL, 12.5f, 6, 0f, new ItemEnchantments(0x8301_0204_0301_0204UL, 2), new ItemSockets(0x0D02));
            food = new ItemSlot(first.Log, 3, FreshnessSeconds: 45.5f);
            ann = (await first.JoinWorldAsync(Ann, "Ann", 0L, (0, sword), (1, food)).ConfigureAwait(true)).Id;
            sword = first.Bag(Ann)[0];
            sword.Sockets.Packed.Should().Be(0x0D02);
            food = first.Bag(Ann)[1];
            await first.FoundAsync(Ann).ConfigureAwait(true);
            await first.SendAsync(Ann, GuildVaultAction.Deposit, vaultSlot: 0, bagSlot: 0).ConfigureAwait(true);
            await first.SendAsync(Ann, GuildVaultAction.Deposit, vaultSlot: 1, bagSlot: 1).ConfigureAwait(true);
            first.Step(120);
            await first.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        }

        clock.Now = clock.Now.AddDays(30);
        using GuildVaultFixture second = await GuildVaultFixture.CreateAsync(provider, first.Database, clock).ConfigureAwait(true);
        second.Enter(Ann, (await second.Stores.Characters.FindByIdAsync(ann).ConfigureAwait(true))!);
        second.Step(2);
        (await second.SendAsync(Ann, GuildVaultAction.Open).ConfigureAwait(true)).Slots.Select(s => s.Item).Should().Equal(sword, food);
        await second.SendAsync(Ann, GuildVaultAction.Withdraw, vaultSlot: 0, bagSlot: 0).ConfigureAwait(true);
        await second.SendAsync(Ann, GuildVaultAction.Withdraw, vaultSlot: 1, bagSlot: 1).ConfigureAwait(true);

        (await second.SavedAsync(ann).ConfigureAwait(true)).Bag.Should().Equal(new Dictionary<int, ItemSlot> { [0] = sword, [1] = food });
    }

    [Theory]
    [OnEachProvider]
    public async Task Donate_DestroysTheGold_LogsIt_AndLevelsUpAtTheExactThresholds(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        Guid ann = (await f.JoinWorldAsync(Ann, "Ann", 250_000L).ConfigureAwait(true)).Id;
        await f.FoundAsync(Ann).ConfigureAwait(true);

        (long Gold, byte Level, byte Slots, long Next)[] steps =
        [
            (9_999L, 1, 18, 10_000L),
            (1L, 2, 27, 35_000L),
            (24_999L, 2, 27, 35_000L),
            (1L, 3, 36, 95_000L),
            (60_000L, 4, 45, 245_000L),
            (149_999L, 4, 45, 245_000L),
            (1L, 5, 54, 0L),
        ];
        foreach ((long gold, byte level, byte slots, long next) in steps)
        {
            GuildVaultView view = await f.SendAsync(Ann, GuildVaultAction.Donate, gold: gold).ConfigureAwait(true);
            (view.Result, view.Level, view.SlotCount, view.NextLevelGold).Should().Be((GuildVaultResult.Ok, level, slots, next));
        }

        (await f.SendAsync(Ann, GuildVaultAction.Donate, gold: 1L).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.MaxLevel);
        f.Gold(Ann).Should().Be(5_000L);
        (await f.SavedAsync(ann).ConfigureAwait(true)).Gold.Should().Be(5_000L);
        (await f.SavedVaultAsync().ConfigureAwait(true)).Donated.Should().Be(245_000L);
        IReadOnlyList<GuildVaultLogEntry> log = f.Sink.Logs.Last().Lines;
        log.Should().HaveCount(7).And.OnlyContain(l => l.Kind == GuildVaultLogKind.Donate);
        log[0].Amount.Should().Be(1L);
    }

    [Theory]
    [OnEachProvider]
    public async Task Donate_MoreThanTheWallet_OrAwayFromTheChest_ChangesNothing(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        await f.JoinWorldAsync(Ann, "Ann", 100L).ConfigureAwait(true);
        CharacterRecord far = await f.CreateCharacterAsync(Guid.NewGuid(), "Bob", 100L).ConfigureAwait(true);
        f.Enter(Bob, far with { PositionX = far.PositionX + 1000f });
        f.Step(4);
        await f.FoundAsync(Ann, (Bob, "Bob")).ConfigureAwait(true);

        (await f.SendAsync(Ann, GuildVaultAction.Donate, gold: 101L).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.NotEnoughGold);
        (await f.SendAsync(Bob, GuildVaultAction.Donate, gold: 1L).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.OutOfReach);

        f.Gold(Ann).Should().Be(100L);
        (await f.SavedVaultAsync().ConfigureAwait(true)).Donated.Should().Be(0L);
    }

    [Theory]
    [OnEachProvider(HandReachWorldTests.Between.Nothing)]
    [OnEachProvider(HandReachWorldTests.Between.Table)]
    [OnEachProvider(HandReachWorldTests.Between.Wall)]
    [OnEachProvider(HandReachWorldTests.Between.Rock)]
    [OnEachProvider(HandReachWorldTests.Between.Step)]
    public async Task Open_TwoTilesFromTheChest_IsGrantedUnlessRockAWallOrAStepStandsBetween(
        DatabaseProvider provider, HandReachWorldTests.Between between)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        await f.JoinWorldAsync(Ann, "Ann").ConfigureAwait(true);
        await f.FoundAsync(Ann).ConfigureAwait(true);

        // Ground laid by hand round the chest, the hero two tiles west of it.
        (int x, int y) = GuildVaultSite.Tile;
        ChunkWorld2D world = f.World.DefaultWorld.Chunks;
        for (int ty = y - 3; ty <= y + 3; ty++)
        {
            for (int tx = x - 4; tx <= x + 2; tx++)
            {
                byte height = (byte)(between == HandReachWorldTests.Between.Step && tx >= x ? 1 : 0);
                world.LayTile(tx, ty, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, between == HandReachWorldTests.Between.Rock && tx == x - 1, 0, height));
            }
        }

        if (between is HandReachWorldTests.Between.Wall or HandReachWorldTests.Between.Table)
        {
            world.Buildings.ForcePlaceStructure(
                x - 1, y, between == HandReachWorldTests.Between.Wall ? StructureKind.StoneWall : StructureKind.WoodTable);
        }

        f.World.DefaultWorld.Players.TryGetByConnection(Ann, out PlayerState? ann).Should().BeTrue();
        float tile = f.World.DefaultWorld.TileSize;
        f.World.DefaultWorld.Simulation.Entities.SetTransform(ann!.Entity, new Transform2D(new Vector2((x - 1.5f) * tile, (y + 0.5f) * tile)));

        GuildVaultResult expected = between is HandReachWorldTests.Between.Nothing or HandReachWorldTests.Between.Table
            ? GuildVaultResult.Ok
            : GuildVaultResult.OutOfReach;
        (await f.SendAsync(Ann, GuildVaultAction.Open).ConfigureAwait(true)).Result.Should().Be(expected);
    }

    [Theory]
    [OnEachProvider]
    public async Task Duel_AndVault_ExcludeEachOther(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider, duelsAtTheVault: true).ConfigureAwait(true);
        await f.JoinWorldAsync(Ann, "Ann", 0L, Stacks(f, 2)).ConfigureAwait(true);
        await f.JoinWorldAsync(Bob, "Bob").ConfigureAwait(true);
        await f.FoundAsync(Ann, (Bob, "Bob")).ConfigureAwait(true);
        (ulong ann, ulong bob) = (f.NetworkIds[Ann], f.NetworkIds[Bob]);

        (Task entered, TaskCompletionSource release) = f.Vault.HoldNextCommit();
        Task deposit = f.Start(Ann, GuildVaultAction.Deposit, bagSlot: 0);
        await f.UntilAsync(entered).ConfigureAwait(true);
        (await DuelAsync(f, Bob, DuelAction.Invite, ann).ConfigureAwait(true)).Should().Be(DuelResult.Busy);
        release.SetResult();
        await f.PumpAsync(deposit).ConfigureAwait(true);

        (await DuelAsync(f, Bob, DuelAction.Invite, ann).ConfigureAwait(true)).Should().Be(DuelResult.None);
        (await DuelAsync(f, Ann, DuelAction.Accept, bob).ConfigureAwait(true)).Should().Be(DuelResult.None);
        (await f.SendAsync(Ann, GuildVaultAction.Deposit, bagSlot: 1).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.Unavailable);
        f.Bag(Ann).Keys.Should().Equal(1);
    }

    private static async Task<DuelResult> DuelAsync(GuildVaultFixture f, ulong connection, DuelAction action, ulong target)
    {
        ValueTask<WorldMutationOutcome> submitted = f.World.DuelsOf(connection).SubmitDuelCommandAsync(connection, action, target);
        f.Step(1);
        return (DuelResult)(await submitted.ConfigureAwait(true)).Revision;
    }

    [Theory]
    [OnEachProvider(false)]
    [OnEachProvider(true)]
    public async Task HeldCommit_RefusesTradeAndChest_SoNothingIsSavedTwice(DatabaseProvider provider, bool tradeAskedBeforeTheHold)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        Guid ann = (await f.JoinWorldAsync(Ann, "Ann", 5L, (0, new ItemSlot(f.Sword, 1)), (1, new ItemSlot(f.Log, 3))).ConfigureAwait(true)).Id;
        Guid bob = (await f.JoinWorldAsync(Bob, "Bob").ConfigureAwait(true)).Id;
        await f.FoundAsync(Ann).ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        (int x, int y) = PlaceStorageChest(f);
        if (tradeAskedBeforeTheHold)
        {
            await RequestTradeAsync(f).ConfigureAwait(true);
        }

        (Task entered, TaskCompletionSource release) = f.Vault.HoldNextCommit();
        Task donate = f.Start(Ann, GuildVaultAction.Donate, gold: 1L);
        await f.UntilAsync(entered).ConfigureAwait(true);
        await TradeSwordAndGoldAsync(f, request: !tradeAskedBeforeTheHold).ConfigureAwait(true);
        await PutLogsInChestAsync(f, x, y).ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        release.SetResult();
        await f.PumpAsync(donate).ConfigureAwait(true);

        // No further flush: these are the rows a crash would leave behind.
        (Dictionary<int, ItemSlot> annBag, long annGold) = await f.SavedAsync(ann).ConfigureAwait(true);
        (Dictionary<int, ItemSlot> bobBag, long bobGold) = await f.SavedAsync(bob).ConfigureAwait(true);
        annBag.Values.Concat(bobBag.Values).Count(s => s.ItemId == f.Sword).Should().Be(1);
        (annGold + bobGold).Should().Be(4L);
        annBag.Should().ContainKey(1);
        ChestLogs(f, x, y).Should().Be(0);
    }

    [Theory]
    [OnEachProvider(false)]
    [OnEachProvider(true)]
    public async Task Shutdown_WithACommitUnfinishedOrFailed_LeavesOneOfEverything(DatabaseProvider provider, bool commitFails)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        Guid ann = (await f.JoinWorldAsync(Ann, "Ann", 5L, (0, new ItemSlot(f.Sword, 1)), (1, new ItemSlot(f.Log, 3))).ConfigureAwait(true)).Id;
        Guid bob = (await f.JoinWorldAsync(Bob, "Bob").ConfigureAwait(true)).Id;
        await f.FoundAsync(Ann).ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        (int x, int y) = PlaceStorageChest(f);
        if (commitFails)
        {
            await f.Database.BreakAsync("guild_vault_log", "INSERT").ConfigureAwait(true);
        }

        (Task entered, TaskCompletionSource release) = f.Vault.HoldNextCommit();
        Task donate = f.Start(Ann, GuildVaultAction.Donate, gold: 1L);
        await f.UntilAsync(entered).ConfigureAwait(true);
        await TradeSwordAndGoldAsync(f, request: true).ConfigureAwait(true);
        await PutLogsInChestAsync(f, x, y).ConfigureAwait(true);
        if (commitFails)
        {
            release.SetResult();
        }

        // The host's order on the way out: refuse what waits, then flush. No tick runs any more.
        f.World.FailPendingCommands();
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        if (commitFails)
        {
            await donate.ConfigureAwait(true);
        }

        (Dictionary<int, ItemSlot> annBag, long annGold) = await f.SavedAsync(ann).ConfigureAwait(true);
        (Dictionary<int, ItemSlot> bobBag, long bobGold) = await f.SavedAsync(bob).ConfigureAwait(true);
        annBag.Values.Concat(bobBag.Values).Count(s => s.ItemId == f.Sword).Should().Be(1);
        (annGold + bobGold).Should().Be(5L);
        (ChestLogs(f, x, y) + annBag.Values.Where(s => s.ItemId == f.Log).Sum(s => s.Quantity)).Should().Be(3);
        release.TrySetResult();
    }

    [Theory]
    [OnEachProvider]
    public async Task UnsavedTrade_KeepsTheVaultShutUntilBothSidesAreSaved(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        await f.JoinWorldAsync(Ann, "Ann", 5L, (0, new ItemSlot(f.Sword, 1))).ConfigureAwait(true);
        await f.JoinWorldAsync(Bob, "Bob").ConfigureAwait(true);
        await f.FoundAsync(Ann).ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        await TradeSwordAndGoldAsync(f, request: true).ConfigureAwait(true);
        f.Bag(Bob).Should().ContainSingle("the trade went through");

        (await f.SendAsync(Ann, GuildVaultAction.Donate, gold: 1L).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.Unavailable);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        (await f.SendAsync(Ann, GuildVaultAction.Donate, gold: 1L).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.Ok);
    }

    private static async Task<OpStatus> TickedAsync(GuildVaultFixture f, ValueTask<WorldMutationOutcome> submitted)
    {
        f.Step(1);
        return (await submitted.ConfigureAwait(true)).Status;
    }

    private static async Task RequestTradeAsync(GuildVaultFixture f) =>
        _ = await TickedAsync(f, f.World.PlayerTradeOf(Ann).SubmitTradeRequestAsync(Ann, f.NetworkIds[Bob])).ConfigureAwait(true);

    /// <summary>A whole trade, Ann's sword and 1 gold to Bob, as far as the server lets it go.</summary>
    private static async Task TradeSwordAndGoldAsync(GuildVaultFixture f, bool request)
    {
        IWorldPlayerTradeService trade = f.World.PlayerTradeOf(Ann);
        if (request)
        {
            await RequestTradeAsync(f).ConfigureAwait(true);
        }

        _ = await TickedAsync(f, trade.SubmitTradeRespondAsync(Bob, f.NetworkIds[Ann], accept: true)).ConfigureAwait(true);
        if (!f.World.DefaultWorld.TradeTable.TryGet(Ann, out ActivePlayerTrade? session))
        {
            return;
        }

        _ = await TickedAsync(f, trade.SubmitTradeOfferAsync(Ann, session.Id, 1L, [0], [(ushort)f.Sword], [1])).ConfigureAwait(true);
        _ = await TickedAsync(f, trade.SubmitTradeCommandAsync(Ann, session.Id, PlayerTradeAction.Lock, session.Agreement.Revision)).ConfigureAwait(true);
        _ = await TickedAsync(f, trade.SubmitTradeCommandAsync(Bob, session.Id, PlayerTradeAction.Lock, session.Agreement.Revision)).ConfigureAwait(true);
        f.Step(120);
        _ = await TickedAsync(f, trade.SubmitTradeCommandAsync(Ann, session.Id, PlayerTradeAction.Confirm, session.Agreement.Revision)).ConfigureAwait(true);
        _ = await TickedAsync(f, trade.SubmitTradeCommandAsync(Bob, session.Id, PlayerTradeAction.Confirm, session.Agreement.Revision)).ConfigureAwait(true);
    }

    private static (int X, int Y) PlaceStorageChest(GuildVaultFixture f)
    {
        (int x, int y) = GuildVaultSite.Tile;
        f.World.DefaultWorld.Chunks.Buildings.ForcePlaceStructure(x + 1, y + 1, StructureKind.WoodChest);
        return (x + 1, y + 1);
    }

    private static async Task PutLogsInChestAsync(GuildVaultFixture f, int x, int y)
    {
        _ = await TickedAsync(f, f.World.StorageOf(Ann).SubmitChestOpenAsync(Ann, x, y, true)).ConfigureAwait(true);
        _ = await TickedAsync(f, f.World.StorageOf(Ann).SubmitChestTransferAsync(Ann, x, y, 0, take: false, 1, 3, (ushort)f.Log)).ConfigureAwait(true);
    }

    private static int ChestLogs(GuildVaultFixture f, int x, int y)
    {
        if (!f.World.DefaultWorld.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta) ||
            !delta!.Contents.TryGetChest(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), out ChestState? chest))
        {
            return 0;
        }

        int logs = 0;
        for (int i = 0; i < ChestState.SlotCount; i++)
        {
            StoredItemSlot slot = chest!.GetSlot(i);
            logs += slot.ItemId == f.Log ? slot.Quantity : 0;
        }

        return logs;
    }

    [Theory]
    [OnEachProvider]
    public async Task GuildChest_IsNotAnOrdinaryStorageChest(DatabaseProvider provider)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(provider).ConfigureAwait(true);
        await f.JoinWorldAsync(Ann, "Ann").ConfigureAwait(true);
        (int x, int y) = Carbon.Economy.Vault.GuildVaultSite.Tile;

        ValueTask<WorldMutationOutcome> open = f.World.StorageOf(Ann).SubmitChestOpenAsync(Ann, x, y, open: true);
        f.Step(2);

        (await open.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);
    }

    private static (int Slot, ItemSlot Item)[] Stacks(GuildVaultFixture f, int count) =>
        [.. Enumerable.Range(0, count).Select(i => (i, new ItemSlot(f.Sword, 1, (ulong)(1000 + i), 10f)))];

    private sealed class TwoWorlds(WorldDirectory first, WorldDirectory second) : IPreparedStepWorld<GuildVaultTicket>
    {
        public ValueTask PrepareAsync(GuildVaultTicket ticket) => (ticket.ConnectionId == 3UL ? second : first).VaultSteps.PrepareAsync(ticket);

        public ValueTask CompleteAsync(GuildVaultTicket ticket, bool committed) => first.VaultSteps.CompleteAsync(ticket, committed);
    }
}
