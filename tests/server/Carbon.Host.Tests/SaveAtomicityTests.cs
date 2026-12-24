// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using FluentAssertions;
using Xunit;
using F = Carbon.Host.Tests.SaveAtomicityFixture;

namespace Carbon.Host.Tests;

/// <summary>Prompt 99: a character is never saved without what it exchanged items with, and never lives twice.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class SaveAtomicityTests
{
    private const ulong ConnA = 9901UL;
    private const ulong ConnB = 9902UL;
    private const ulong ConnAgain = 9903UL;

    [Fact]
    public async Task TryEnterWorld_WithAnOlderRecord_EntersWithWhatTheEndedSessionHolds()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        CharacterRecord old = await f.JoinAsync(ConnA, "Alda", (0, f.Log, 10)).ConfigureAwait(true);
        f.PlaceChest();
        await f.MoveChestAsync(ConnA, take: false, bagSlot: 0, quantity: 4).ConfigureAwait(true);

        f.Enter(ConnAgain, old);

        f.Count(ConnAgain, f.Log).Should().Be(6, "four logs are in the chest");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Flush_StoppedAfterAnyWrite_NeitherDoublesNorLosesWhatWasPutInAChest(int writes)
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        CharacterRecord alda = await f.JoinAsync(ConnA, "Alda", (0, f.Log, 10)).ConfigureAwait(true);
        f.PlaceChest();
        await f.TryFlushAsync().ConfigureAwait(true);
        await f.MoveChestAsync(ConnA, take: false, bagSlot: 0, quantity: 4).ConfigureAwait(true);

        f.Power.WritesLeft = writes;
        await f.TryFlushAsync().ConfigureAwait(true);

        int chest = await f.SavedChestLogsAsync().ConfigureAwait(true);
        (chest + await f.SavedCountAsync(alda.Id, f.Log).ConfigureAwait(true)).Should().Be(10);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public async Task AuctionAfterAChestMove_StoppedAfterAnyWrite_NeitherDoublesNorLoses(int writes, bool take)
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        CharacterRecord alda = await f.JoinAsync(ConnA, "Alda", (0, f.Log, 15), (1, f.Sword, 1)).ConfigureAwait(true);
        f.PlaceChest();
        if (take)
        {
            await f.MoveChestAsync(ConnA, take: false, bagSlot: 0, quantity: 5).ConfigureAwait(true);
        }

        await f.TryFlushAsync().ConfigureAwait(true);
        await f.MoveChestAsync(ConnA, take, bagSlot: take ? ushort.MaxValue : (ushort)0, quantity: 4).ConfigureAwait(true);

        f.Power.WritesLeft = writes;
        Task listing = f.NewAuction().CreateAsync(ConnA, 1, (ushort)f.Sword, 1, 50L).AsTask();
        await f.PumpAsync(listing).ConfigureAwait(true);

        int chest = await f.SavedChestLogsAsync().ConfigureAwait(true);
        (chest + await f.SavedCountAsync(alda.Id, f.Log).ConfigureAwait(true)).Should().Be(15);
        long listed = await f.ScalarAsync("SELECT COUNT(*) FROM auction_listings").ConfigureAwait(true);
        (listed + await f.SavedCountAsync(alda.Id, f.Sword).ConfigureAwait(true)).Should().Be(1);
        if (writes == 2)
        {
            listed.Should().Be(1, "the commit waits for the save, it is not refused");
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ZoneChangeAfterATrade_StoppedAfterAnyWrite_NeitherDoublesNorLoses(int writes)
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        CharacterRecord alda = await f.JoinAsync(ConnA, "Alda", (0, f.Log, 10)).ConfigureAwait(true);
        CharacterRecord bren = await f.JoinAsync(ConnB, "Bren").ConfigureAwait(true);
        await f.TryFlushAsync().ConfigureAwait(true);
        await f.TradeAsync(ConnA, ConnB, bagSlot: 0, quantity: 4).ConfigureAwait(true);

        f.Power.WritesLeft = writes;
        try
        {
            _ = await f.World.SubmitAdminWorldTransferAsync(ConnA, "overworld").ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or AggregateException)
        {
        }

        (await f.SavedCountAsync(alda.Id, f.Log).ConfigureAwait(true) + await f.SavedCountAsync(bren.Id, f.Log).ConfigureAwait(true))
            .Should().Be(10);
    }

    [Fact]
    public async Task WarFighter_SelectedOnASecondConnection_LivesOnceWithOneBag()
    {
        using GuildWarFixture f = await GuildWarFixture.CreateAsync().ConfigureAwait(true);
        ulong[] a = await f.GuildAsync("AAA", 3).ConfigureAwait(true);
        ulong[] b = await f.GuildAsync("BBB", 3).ConfigureAwait(true);
        CharacterRecord before = await f.SavedAsync(a[0]).ConfigureAwait(true);
        await f.StartWarAsync(a, b).ConfigureAwait(true);
        const ulong second = 7777UL;

        f.Directory.TryEnterWorld(second, before).Status.Should().Be(OpStatus.Ok);

        f.Field.Players.TryGetByConnection(a[0], out _).Should().BeFalse("the older session ends in whatever world it is in");
        (await f.Directory.SubmitDestroyInventoryItemAsync(second, 0, 1, (ushort)f.Item("copper_sword").ItemId)
            .PumpAsync(f.Directory).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        f.StepSeconds(Carbon.Combat.War.GuildWarRules.FightSeconds + 60);
        await f.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        CharacterRecord saved = await f.SavedAsync(a[0]).ConfigureAwait(true);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        InventoryBinaryCodec.TryDeserializeInto(saved.InventoryBlob, bag).Should().BeTrue();
        bag.GetSlot(0).IsEmpty.Should().BeTrue("the bag of the war session does not come back");
        saved.WorldId.Should().Be("skyhaven");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Codex_WhoseLoadFailed_IsNotWrittenUntilTheLoadSucceeds_AndKeepsBoth(bool leavesFirst)
    {
        Guid characterId = Guid.NewGuid();
        PlayerCodexState stored = new();
        _ = stored.RecordMonsterKill(134);
        _ = stored.TryDiscoverItem(999);
        FlakyCodexStore codex = new(CodexBinaryCodec.Serialize(characterId, stored, DateTimeOffset.UnixEpoch)) { Fails = true };
        using F f = await F.CreateAsync().ConfigureAwait(true);
        AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
        {
            ChunkDeltaStore = NSubstitute.Substitute.For<IChunkDeltaStore>(),
            CharacterStore = NSubstitute.Substitute.For<ICharacterStore>(),
            CodexStore = codex,
            OutboundSink = new NullOutboundSink(),
            WorldSeed = 1337UL,
            TileSize = 32f,
            Frequency = 0.0008f,
            TickRate = 30,
        });
        CharacterRecord record = await f.CreateCharacterAsync("Alda", (0, f.Log, 3)).ConfigureAwait(true) with { Id = characterId };
        world.TryEnterWorld(ConnA, record).Status.Should().Be(OpStatus.Ok);
        await world.WaitForCodexHydrationAsync().ConfigureAwait(true);
        world.Players.TryGetByConnection(ConnA, out PlayerState? player).Should().BeTrue();
        _ = player!.Codex.RecordMonsterKill(134);
        if (leavesFirst)
        {
            world.LeaveWorld(ConnA).Should().BeTrue();
        }

        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        codex.Writes.Should().Be(0, "a codex that was never read must not replace the stored one");

        codex.Fails = false;
        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        PlayerCodexState saved = new();
        CodexBinaryCodec.DeserializeInto(codex.Row, saved);
        saved.GetKillCount(134).Should().Be(2U);
        saved.HasDiscoveredItem(999).Should().BeTrue();
        saved.HasDiscoveredItem(f.Log).Should().BeTrue();
    }

    private sealed class FlakyCodexStore(CharacterCodexRecord row) : ICodexStore
    {
        public CharacterCodexRecord Row { get; private set; } = row;

        public bool Fails { get; set; }

        public int Writes { get; private set; }

        public Task<CharacterCodexRecord?> LoadAsync(Guid characterId, CancellationToken ct = default) =>
            this.Fails ? throw new IOException("the store is down") : Task.FromResult<CharacterCodexRecord?>(this.Row);

        public Task UpsertAsync(CharacterCodexRecord record, CancellationToken ct = default)
        {
            this.Writes++;
            this.Row = record;
            return Task.CompletedTask;
        }
    }
}

internal static class SaveAtomicityPump
{
    /// <summary>Ticks every world until the command is answered.</summary>
    public static async Task<WorldMutationOutcome> PumpAsync(this ValueTask<WorldMutationOutcome> pending, WorldDirectory world)
    {
        Task<WorldMutationOutcome> task = pending.AsTask();
        for (int i = 0; i < 4000 && !task.IsCompleted; i++)
        {
            world.StepFixedTick();
            _ = await Task.WhenAny(task, Task.Delay(2)).ConfigureAwait(true);
        }

        return await task.ConfigureAwait(true);
    }
}
