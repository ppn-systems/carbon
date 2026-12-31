// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Social.Vault;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.World;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy.Vault;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS.Components;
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

    [Fact]
    public async Task Withdraw_AMember_WaitsADay_ThenTakesFiveStacksPerDay_AcrossARestart()
    {
        TestDatabase database;
        ManualClock clock = new(GuildVaultFixture.ClockStart);
        Guid bobId;
        using GuildVaultFixture first = await GuildVaultFixture.CreateAsync(time: clock).ConfigureAwait(true);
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

        using GuildVaultFixture second = await GuildVaultFixture.CreateAsync(database, clock).ConfigureAwait(true);
        second.Enter(Bob, (await second.Stores.Characters.FindByIdAsync(bobId).ConfigureAwait(true))!);
        second.Step(4);
        second.Bag(Bob).Values.Sum(s => s.Quantity).Should().Be(5);
        (await second.SendAsync(Bob, GuildVaultAction.Withdraw, vaultSlot: 5).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.DailyLimit);

        clock.Now = clock.Now.AddDays(1);
        (await second.SendAsync(Bob, GuildVaultAction.Withdraw, vaultSlot: 5).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.Ok);
    }

    [Fact]
    public async Task Withdraw_AfterLeavingAndRejoiningTheSameDay_KeepsTheDailyCount()
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync().ConfigureAwait(true);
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

        await f.Social.Requests.GuildAsync(Bob, GuildVerb.Leave, null).ConfigureAwait(true);
        await f.InviteAsync(Ann, Bob, "Bob").ConfigureAwait(true);
        (await f.SendAsync(Bob, GuildVaultAction.Withdraw, vaultSlot: 5).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.JoinedTooRecently);

        f.Time.Now = f.Time.Now.AddHours(2);
        (await f.SendAsync(Bob, GuildVaultAction.Withdraw, vaultSlot: 5).ConfigureAwait(true)).Result.Should().Be(GuildVaultResult.DailyLimit);
    }

    [Fact]
    public async Task Kick_WithTheWindowOpen_EndsTheRightToUseItAtOnce_AndStopsThePushes()
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync().ConfigureAwait(true);
        await f.JoinWorldAsync(Ann, "Ann", 0L, Stacks(f, 2)).ConfigureAwait(true);
        await f.JoinWorldAsync(Bob, "Bob", 500L, Stacks(f, 1)).ConfigureAwait(true);
        await f.FoundAsync(Ann, (Bob, "Bob")).ConfigureAwait(true);
        await f.SendAsync(Ann, GuildVaultAction.Deposit, bagSlot: 0).ConfigureAwait(true);
        (await f.SendAsync(Bob, GuildVaultAction.Open).ConfigureAwait(true)).Slots.Should().ContainSingle();

        await f.Social.Requests.GuildAsync(Ann, GuildVerb.Kick, "Bob").ConfigureAwait(true);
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

    [Fact]
    public async Task DisbandAndLastLeave_WithItemsInTheVault_AreRefused_UntilItIsEmpty()
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync().ConfigureAwait(true);
        await f.JoinWorldAsync(Ann, "Ann", 0L, Stacks(f, 1)).ConfigureAwait(true);
        await f.FoundAsync(Ann).ConfigureAwait(true);
        await f.SendAsync(Ann, GuildVaultAction.Deposit, bagSlot: 0).ConfigureAwait(true);

        foreach (GuildVerb action in new[] { GuildVerb.Disband, GuildVerb.Leave })
        {
            f.Lines.Sent.Clear();
            await f.Social.Requests.GuildAsync(Ann, action, null).ConfigureAwait(true);
            f.Lines.Sent.Should().Equal((Ann, SystemNoticeKind.GuildVaultNotEmpty));
            f.Social.GuildCount.Should().Be(1);
        }

        await f.SendAsync(Ann, GuildVaultAction.Withdraw, vaultSlot: 0).ConfigureAwait(true);
        await f.Social.Requests.GuildAsync(Ann, GuildVerb.Leave, null).ConfigureAwait(true);
        f.Social.GuildCount.Should().Be(0);
    }

    [Fact]
    public async Task TwoMembers_TakingTheSameSlotFromTwoWorlds_GetItOnce()
    {
        WorldDirectory? second = null;
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync(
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
        await f.Social.Requests.GuildAsync(Ann, GuildVerb.Promote, "Cid").ConfigureAwait(true);
        await f.SendAsync(Ann, GuildVaultAction.Deposit, bagSlot: 0, other: second).ConfigureAwait(true);

        Task mine = f.Start(Ann, GuildVaultAction.Withdraw, vaultSlot: 0);
        Task theirs = f.Start(Cid, GuildVaultAction.Withdraw, vaultSlot: 0);
        await f.PumpAsync(Task.WhenAll(mine, theirs), second).ConfigureAwait(true);

        new[] { f.Sink.Last(Ann).Result, f.Sink.Last(Cid).Result }.Should().BeEquivalentTo([GuildVaultResult.Ok, GuildVaultResult.SlotChanged]);
        List<(ushort SlotIndex, ItemSlot Slot)> other = [];
        second.TryGetInventorySnapshot(Cid, other).Should().BeTrue();
        (f.Bag(Ann).Values.Sum(s => s.Quantity) + other.Where(s => !s.Slot.IsEmpty).Sum(s => s.Slot.Quantity)).Should().Be(1);
    }

    [Fact]
    public async Task DepositRestartWithdraw_KeepsEveryFieldOfTheItem_AndFreshnessDoesNotRun()
    {
        ManualClock clock = new(GuildVaultFixture.ClockStart);
        Guid ann;
        ItemSlot sword;
        ItemSlot food;
        using GuildVaultFixture first = await GuildVaultFixture.CreateAsync(time: clock).ConfigureAwait(true);
        {
            sword = new ItemSlot(first.Sword, 1, 444555UL, 12.5f, 6, 0f, new ItemEnchantments(0x8301_0204_0301_0204UL, 2), new ItemSockets(0xFF02));
            food = new ItemSlot(first.Log, 3, FreshnessSeconds: 45.5f);
            ann = (await first.JoinWorldAsync(Ann, "Ann", 0L, (0, sword), (1, food)).ConfigureAwait(true)).Id;
            sword = first.Bag(Ann)[0];
            sword.Sockets.Packed.Should().Be(0xFF02);
            food = first.Bag(Ann)[1];
            await first.FoundAsync(Ann).ConfigureAwait(true);
            await first.SendAsync(Ann, GuildVaultAction.Deposit, vaultSlot: 0, bagSlot: 0).ConfigureAwait(true);
            await first.SendAsync(Ann, GuildVaultAction.Deposit, vaultSlot: 1, bagSlot: 1).ConfigureAwait(true);
            first.Step(120);
            await first.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        }

        clock.Now = clock.Now.AddDays(30);
        using GuildVaultFixture second = await GuildVaultFixture.CreateAsync(first.Database, clock).ConfigureAwait(true);
        second.Enter(Ann, (await second.Stores.Characters.FindByIdAsync(ann).ConfigureAwait(true))!);
        second.Step(2);
        (await second.SendAsync(Ann, GuildVaultAction.Open).ConfigureAwait(true)).Slots.Select(s => s.Item).Should().Equal(sword, food);
        await second.SendAsync(Ann, GuildVaultAction.Withdraw, vaultSlot: 0, bagSlot: 0).ConfigureAwait(true);
        await second.SendAsync(Ann, GuildVaultAction.Withdraw, vaultSlot: 1, bagSlot: 1).ConfigureAwait(true);

        (await second.SavedAsync(ann).ConfigureAwait(true)).Bag.Should().Equal(new Dictionary<int, ItemSlot> { [0] = sword, [1] = food });
    }

    [Fact]
    public async Task Donate_DestroysTheGold_LogsIt_AndLevelsUpAtTheExactThresholds()
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync().ConfigureAwait(true);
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

    [Fact]
    public async Task Donate_MoreThanTheWallet_OrAwayFromTheChest_ChangesNothing()
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync().ConfigureAwait(true);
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
    [InlineData(HandReachWorldTests.Between.Nothing)]
    [InlineData(HandReachWorldTests.Between.Table)]
    [InlineData(HandReachWorldTests.Between.Wall)]
    [InlineData(HandReachWorldTests.Between.Rock)]
    [InlineData(HandReachWorldTests.Between.Step)]
    public async Task Open_TwoTilesFromTheChest_IsGrantedUnlessRockAWallOrAStepStandsBetween(HandReachWorldTests.Between between)
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync().ConfigureAwait(true);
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

    [Fact]
    public async Task UnsavedTrade_KeepsTheVaultShutUntilBothSidesAreSaved()
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync().ConfigureAwait(true);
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

    [Fact]
    public async Task GuildChest_IsNotAnOrdinaryStorageChest()
    {
        using GuildVaultFixture f = await GuildVaultFixture.CreateAsync().ConfigureAwait(true);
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
