// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Items.Serialization;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Contracts.Items;
using Carbon.Maps.Props;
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

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ZoneChangeWhileAFlushIsWriting_StoppedAfterAnyWrite_NeitherDoublesNorLoses(int writes)
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        CharacterRecord alda = await f.JoinAsync(ConnA, "Alda", (0, f.Log, 15)).ConfigureAwait(true);
        f.PlaceChest();
        await f.MoveChestAsync(ConnA, take: false, bagSlot: 0, quantity: 5).ConfigureAwait(true);
        await f.TryFlushAsync().ConfigureAwait(true);
        await f.MoveChestAsync(ConnA, take: false, bagSlot: 0, quantity: 1).ConfigureAwait(true);

        // The flush has collected chest and bag and is in the store while the player takes and leaves.
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Power.Gate = gate;
        Task flush = f.TryFlushAsync();
        await f.Power.Waiting.Task.ConfigureAwait(true);
        await f.MoveChestAsync(ConnA, take: true, bagSlot: ushort.MaxValue, quantity: 4).ConfigureAwait(true);
        Task transfer = f.World.SubmitAdminWorldTransferAsync(ConnA, "overworld").AsTask();

        f.Power.WritesLeft = 1 + writes;
        gate.SetResult();
        await flush.ConfigureAwait(true);
        try
        {
            await transfer.ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or AggregateException)
        {
        }

        int chest = await f.SavedChestLogsAsync().ConfigureAwait(true);
        (chest + await f.SavedCountAsync(alda.Id, f.Log).ConfigureAwait(true)).Should().Be(15);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ZoneChangeAfterBlowingAHorn_StoppedAfterAnyWrite_LeavesExactlyOneHorn(int writes)
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        CharacterRecord alda = await JoinAtAGuardPostAsync(f).ConfigureAwait(true);
        BlowHorn(f);
        f.Count(ConnA, Horn(f)).Should().Be(0, "a battle started");

        f.Power.WritesLeft = writes;
        await TransferHomeAsync(f).ConfigureAwait(true);

        (await f.SavedCountAsync(alda.Id, Horn(f)).ConfigureAwait(true) + await f.SavedHornsInMarksAsync().ConfigureAwait(true))
            .Should().Be(1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ZoneChangeAfterAHornCameBack_StoppedAfterAnyWrite_LeavesExactlyOneHorn(int writes)
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        CharacterRecord alda = await JoinAtAGuardPostAsync(f).ConfigureAwait(true);
        BlowHorn(f);
        await f.TryFlushAsync().ConfigureAwait(true);
        await f.RestartAsync().ConfigureAwait(true);
        f.Enter(ConnA, await f.SavedRecordAsync(alda.Id).ConfigureAwait(true));
        f.Step(2 * 30);
        f.Count(ConnA, Horn(f)).Should().Be(1, "the restart cancelled the battle");

        f.Power.WritesLeft = writes;
        await TransferHomeAsync(f).ConfigureAwait(true);

        (await f.SavedCountAsync(alda.Id, Horn(f)).ConfigureAwait(true) + await f.SavedHornsInMarksAsync().ConfigureAwait(true))
            .Should().Be(1);
    }

    // The one row a zone change writes is slow, while the world the player moved into saves what they did there.
    [Fact]
    public async Task ZoneChangeSave_LandingAfterAFlushOfTheNewWorld_DoesNotReplaceTheNewerState()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        CharacterRecord alda = await f.JoinAsync(ConnA, "Alda", (0, f.Log, 15)).ConfigureAwait(true);
        _ = await f.World.SubmitAdminWorldTransferAsync(ConnA, "overworld").ConfigureAwait(true);
        await f.TryFlushAsync().ConfigureAwait(true);
        f.PlaceChest();

        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Power.Gate = gate;
        Task transfer = f.World.SubmitAdminWorldTransferAsync(ConnA, F.Town).AsTask();
        await f.Power.Waiting.Task.ConfigureAwait(true);
        f.Step(4);
        await f.MoveChestAsync(ConnA, take: false, bagSlot: 0, quantity: 4).ConfigureAwait(true);
        Task flush = f.TryFlushAsync();
        _ = await Task.WhenAny(flush, Task.Delay(500)).ConfigureAwait(true);
        gate.SetResult();
        await transfer.ConfigureAwait(true);
        await flush.ConfigureAwait(true);

        (await f.SavedCountAsync(alda.Id, f.Log).ConfigureAwait(true)).Should().Be(11);
        (await f.SavedChestLogsAsync().ConfigureAwait(true)).Should().Be(4);
    }

    // The save still running in the world the player left is slow, while the new world saves them.
    [Fact]
    public async Task SaveOfTheWorldLeft_StillRunning_DoesNotReplaceTheStateTheNewWorldSaved()
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        CharacterRecord alda = await f.JoinAsync(ConnA, "Alda", (0, f.Log, 15)).ConfigureAwait(true);
        _ = await f.World.SubmitAdminWorldTransferAsync(ConnA, "overworld").ConfigureAwait(true);
        await f.TryFlushAsync().ConfigureAwait(true);
        f.PlaceChest();
        AuthoritativeWorld left = f.WorldNamed("overworld");
        left.MarkPlayerDirtyForTransfer(ConnA);

        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Power.Gate = gate;
        Task old = left.FlushDirtyPersistenceAsync();
        await f.Power.Waiting.Task.ConfigureAwait(true);
        Task transfer = f.World.SubmitAdminWorldTransferAsync(ConnA, F.Town).AsTask();
        f.Step(4);
        await f.MoveChestAsync(ConnA, take: false, bagSlot: 0, quantity: 4).ConfigureAwait(true);
        Task newer = f.TownWorld.FlushDirtyPersistenceAsync();
        _ = await Task.WhenAny(newer, Task.Delay(500)).ConfigureAwait(true);
        gate.SetResult();
        await old.ConfigureAwait(true);
        await newer.ConfigureAwait(true);
        await transfer.ConfigureAwait(true);

        (await f.SavedCountAsync(alda.Id, f.Log).ConfigureAwait(true)).Should().Be(11);
        (await f.SavedRecordAsync(alda.Id).ConfigureAwait(true)).WorldId.Should().Be(F.Town);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ZoneChangeAfterPickingUpAnothersHarvest_StoppedAfterAnyWrite_NeverKeepsBothDropAndProp(int writes)
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        _ = await f.JoinAsync(ConnA, "Alda").ConfigureAwait(true);
        CharacterRecord bren = await f.JoinAsync(ConnB, "Bren").ConfigureAwait(true);
        _ = await f.World.SubmitAdminWorldTransferAsync(ConnA, "overworld").ConfigureAwait(true);
        AuthoritativeWorld land = f.WorldNamed("overworld");
        (int x, int y) = FindBushBeside(land, ConnA);
        Vector2 tile = new((x + 0.5f) * land.TileSize, (y + 0.5f) * land.TileSize);
        _ = await f.World.SubmitAdminWorldTransferAsync(ConnA, "overworld", tile + new Vector2(45f, 0f)).ConfigureAwait(true);
        for (int tick = 0; tick < 900 && land.Chunks.TryPeekPropAt(x, y, out _); tick++)
        {
            _ = land.TryHarvestProp(ConnA, x, y);
            f.Step(1);
        }

        land.Chunks.TryPeekPropAt(x, y, out _).Should().BeFalse("Alda felled the bush");
        _ = await f.World.SubmitAdminWorldTransferAsync(ConnB, "overworld", tile).ConfigureAwait(true);
        f.Step(2 * 30);
        f.Bag(ConnB).Should().NotBeEmpty("Bren walked onto what Alda's bush dropped");
        uint drop = f.Bag(ConnB).Values.First().ItemId;

        f.Power.WritesLeft = writes;
        try
        {
            _ = await f.World.SubmitAdminWorldTransferAsync(ConnB, F.Town).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or AggregateException)
        {
        }

        if (await f.SavedCountAsync(bren.Id, drop).ConfigureAwait(true) > 0)
        {
            (await f.SavedPropGoneAsync(x, y).ConfigureAwait(true)).Should().BeTrue("a saved drop with the bush still standing is a copy");
        }
    }

    private static (int X, int Y) FindBushBeside(AuthoritativeWorld land, ulong connection)
    {
        land.Players.TryGetByConnection(connection, out PlayerState? player).Should().BeTrue();
        Vector2 at = land.Simulation.Entities.GetTransform(player!.Entity).Position;
        int cx = (int)MathF.Floor(at.X / land.TileSize);
        int cy = (int)MathF.Floor(at.Y / land.TileSize);
        for (int r = 0; r < 60; r++)
        {
            for (int y = cy - r; y <= cy + r; y++)
            {
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (land.Chunks.TryPeekPropAt(x, y, out MapProp prop) && prop.Type == MapPropKind.Bush)
                    {
                        return (x, y);
                    }
                }
            }
        }

        throw new InvalidOperationException("no bush near the arrival");
    }

    private static uint Horn(F f) => f.Economy.Items.ResolveId("war_horn");

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Flush_StoppedAfterAnyWrite_NeitherDoublesNorLosesWhatACraftTookFromAChest(int writes)
    {
        using SaveAtomicityFixture f = await SaveAtomicityFixture.CreateAsync().ConfigureAwait(true);
        CharacterRecord record = await f.JoinAsync(1UL, "Crafter", (9, f.Log, 5)).ConfigureAwait(true);
        f.PlaceChest(owner: 0UL);
        await f.MoveChestAsync(1UL, take: false, bagSlot: 9, quantity: 5).ConfigureAwait(true);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.TownWorld.TryCraftRecipe(1UL, 1, 2).Should().Be(OpStatus.Ok);
        f.Count(1UL, f.Log).Should().Be(0);

        f.Power.WritesLeft = writes;
        await f.TryFlushAsync().ConfigureAwait(true);
        await f.RestartAsync().ConfigureAwait(true);

        int planks = await f.SavedCountAsync(record.Id, f.Economy.Items.ResolveId("wood_plank")).ConfigureAwait(true);
        int logs = await f.SavedChestLogsAsync().ConfigureAwait(true);
        (logs + (planks / 2)).Should().Be(5, "a plank pair is exactly the log it was made from");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task AuctionAfterACraftFromAChest_StoppedAfterAnyWrite_NeitherDoublesNorLoses(int writes)
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        CharacterRecord alda = await f.JoinAsync(ConnA, "Alda", (1, f.Sword, 1), (9, f.Log, 5)).ConfigureAwait(true);
        f.PlaceChest(owner: 0UL);
        await f.MoveChestAsync(ConnA, take: false, bagSlot: 9, quantity: 5).ConfigureAwait(true);
        await f.TryFlushAsync().ConfigureAwait(true);
        f.TownWorld.TryCraftRecipe(ConnA, 1, 2).Should().Be(OpStatus.Ok);

        // The auction writes the bag on its own, so only the exchange mark takes the chest along.
        f.Power.WritesLeft = writes;
        Task listing = f.NewAuction().CreateAsync(ConnA, 1, (ushort)f.Sword, 1, 50L).AsTask();
        await f.PumpAsync(listing).ConfigureAwait(true);

        int planks = await f.SavedCountAsync(alda.Id, f.Economy.Items.ResolveId("wood_plank")).ConfigureAwait(true);
        int logs = await f.SavedChestLogsAsync().ConfigureAwait(true);
        (logs + (planks / 2)).Should().Be(5, "a plank pair is exactly the log it was made from");
    }

    /// <summary>A saved character with one war horn in the hotbar, beside their guard post on the overworld.</summary>
    private static async Task<CharacterRecord> JoinAtAGuardPostAsync(F f)
    {
        CharacterRecord alda = await f.JoinAsync(ConnA, "Alda", (0, Horn(f), 1)).ConfigureAwait(true);
        _ = await f.World.SubmitAdminWorldTransferAsync(ConnA, "overworld").ConfigureAwait(true);
        AuthoritativeWorld land = f.WorldNamed("overworld");
        land.Players.TryGetByConnection(ConnA, out PlayerState? player).Should().BeTrue();
        Vector2 at = land.Simulation.Entities.GetTransform(player!.Entity).Position;
        land.PlaceOwnedStructure(alda.Id, (int)MathF.Floor(at.X / land.TileSize) + 2, (int)MathF.Floor(at.Y / land.TileSize), StructureKind.GuardPost, StructureRotation.North)
            .Should().Be(BuildOutcomeCode.Ok);
        await f.TryFlushAsync().ConfigureAwait(true);
        return alda;
    }

    private static void BlowHorn(F f)
    {
        f.Step(30); // The action lock of the arrival has run out.
        _ = f.WorldNamed("overworld").EnqueueAttackInput(ConnA, 0UL, f.TownWorld.DefaultSpawnWorldPosition, 0);
        f.Step(1);
    }

    private static async Task TransferHomeAsync(F f)
    {
        try
        {
            _ = await f.World.SubmitAdminWorldTransferAsync(ConnA, F.Town).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or AggregateException)
        {
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BackInTheWorldThatStillOwesThem_TheLastBagIsSaved(bool flushInBetween)
    {
        using F f = await F.CreateAsync().ConfigureAwait(true);
        CharacterRecord alda = await f.JoinAsync(ConnA, "Alda", (0, f.Log, 15)).ConfigureAwait(true);
        f.PlaceChest();
        await f.MoveChestAsync(ConnA, take: false, bagSlot: 0, quantity: 5).ConfigureAwait(true);
        await f.TryFlushAsync().ConfigureAwait(true);
        await f.MoveChestAsync(ConnA, take: true, bagSlot: ushort.MaxValue, quantity: 2).ConfigureAwait(true);

        // The store is down while the player leaves, so the town still owes them when they are back.
        f.Power.WritesLeft = 0;
        Func<Task> leave = async () => await f.World.SubmitAdminWorldTransferAsync(ConnA, "overworld").ConfigureAwait(true);
        _ = await leave.Should().ThrowAsync<Exception>().ConfigureAwait(true);
        f.Power.WritesLeft = int.MaxValue;
        _ = f.World.ApplyDebugOverrides(new WorldDebugOverrides { SpawnWorld = F.Town, SpawnTile = (f.ChestX - 1, f.ChestY) });
        f.Enter(ConnA, alda);
        await f.MoveChestAsync(ConnA, take: true, bagSlot: ushort.MaxValue, quantity: 1).ConfigureAwait(true);
        int last = 13;
        if (flushInBetween)
        {
            await f.TryFlushAsync().ConfigureAwait(true);

            // Once written, nothing is owed any more, so a second flush has nothing to write.
            f.Power.WritesLeft = 10;
            await f.TryFlushAsync().ConfigureAwait(true);
            f.Power.WritesLeft.Should().Be(10);
            f.Power.WritesLeft = int.MaxValue;
            await f.MoveChestAsync(ConnA, take: true, bagSlot: ushort.MaxValue, quantity: 1).ConfigureAwait(true);
            last++;
        }

        f.World.LeaveWorld(ConnA).Should().BeTrue();
        await f.TryFlushAsync().ConfigureAwait(true);

        (await f.SavedCountAsync(alda.Id, f.Log).ConfigureAwait(true)).Should().Be(last);
        (await f.SavedChestLogsAsync().ConfigureAwait(true)).Should().Be(15 - last);
    }

    [Fact]
    public async Task PropHarvest_IsStoredBeforeACommitWritesTheBag()
    {
        (int x, int y) = RegrowthWorldFixture.FindProp(p => p.Type == MapPropKind.Bush, outsideClearing: true);
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using RegrowthWorldFixture f = await RegrowthWorldFixture
            .CreateAsync(RegrowthWorldFixture.Rules(), x, y, ItemSlot.Empty, standOnTile: true, database: database)
            .ConfigureAwait(true);
        _ = f.StrikeUntil(x, y, probe => probe.Destroyed);
        using PersistenceStores stores = database.Open();
        (await stores.ChunkDeltas.LoadAllAsync().ConfigureAwait(true)).Should().BeEmpty("nothing was flushed yet");

        f.World.Players.TryGetByConnection(RegrowthWorldFixture.Conn, out PlayerState? player).Should().BeTrue();
        Guid owner = player!.SourceCharacter.Id;
        MailTicket claim = new()
        {
            ConnectionId = RegrowthWorldFixture.Conn,
            Kind = MailRequestKind.Claim,
            Mail = new MailRecord(1L, Guid.NewGuid(), "Sender", owner, "Grower", string.Empty, 5L, [], long.MaxValue),
        };
        Task answered = f.World.PrepareMailAsync(claim).AsTask();
        await Eventually.UntilAsync(() => answered.IsCompleted, "the ticked world must answer", f.World.StepFixedTick, pauseMilliseconds: 2).ConfigureAwait(true);

        await answered.ConfigureAwait(true);
        claim.Result.Should().Be(MailResultCode.Ok);
        (await stores.ChunkDeltas.LoadAllAsync().ConfigureAwait(true)).Should().NotBeEmpty("the felled prop is stored first");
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
            Time = new ManualClock(),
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

    [Fact]
    public async Task Codex_WhoseStoreIsDown_IsAskedOncePerFlush()
    {
        FlakyCodexStore codex = new(CodexBinaryCodec.Serialize(Guid.NewGuid(), new PlayerCodexState(), DateTimeOffset.UnixEpoch)) { Fails = true };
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
            Time = new ManualClock(),
        });
        world.TryEnterWorld(ConnA, await f.CreateCharacterAsync("Alda").ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        world.TryEnterWorld(ConnB, await f.CreateCharacterAsync("Bren").ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        await world.WaitForCodexHydrationAsync().ConfigureAwait(true);
        int before = codex.Loads;

        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        (codex.Loads - before).Should().Be(1);
    }

    private sealed class FlakyCodexStore(CharacterCodexRecord row) : ICodexStore
    {
        public int Loads { get; private set; }

        public CharacterCodexRecord Row { get; private set; } = row;

        public bool Fails { get; set; }

        public int Writes { get; private set; }

        public Task<CharacterCodexRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
        {
            this.Loads++;
            return this.Fails ? throw new IOException("the store is down") : Task.FromResult<CharacterCodexRecord?>(this.Row);
        }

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
        await Eventually.UntilAsync(() => task.IsCompleted, "the ticked world must answer", world.StepFixedTick, pauseMilliseconds: 2).ConfigureAwait(true);

        return await task.ConfigureAwait(true);
    }
}
