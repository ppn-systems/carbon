// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Handlers.Items;
using Carbon.Host.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Memory.Objects;
using NSubstitute;
using Xunit;
using Carbon.Abstractions.Session;
using RecordingOutboundSink = Carbon.Host.Tests.AuthoritativeWorldMultiplayerTests.RecordingOutboundSink;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Host.Tests;

[Collection(PacketRegistryTestGroup.Name)]
public sealed class SecurityAntiCheatTests
{
    private const float TileSize = 32f;
    private const ulong Conn = 4_200UL;

    [Fact]
    public async Task SubmitPlaceStructureAsync_WithoutBuildHammer_ReturnsForbidden_AndEnforcesHammerTier()
    {
        AuthoritativeWorld world = CreateWorld(new RecordingOutboundSink());
        Vector2 pos = world.DefaultSpawnWorldPosition;
        int tx = (int)MathF.Floor(pos.X / TileSize);
        int ty = (int)MathF.Floor(pos.Y / TileSize);

        // Hero has only materials (wood logs + stone), NO Builder's Hammer.
        byte[] invWithoutHammer = SerializeBag(new ItemSlot(StarterGameCatalog.WoodLog, 10), new ItemSlot(StarterGameCatalog.StoneChunk, 10));
        world.TryEnterWorld(Conn, Character("NoHammer", pos.X, pos.Y, invWithoutHammer)).Status.Should().Be(OpStatus.Ok);

        (int buildTx, int buildTy) = FindFreeAdjacentTile(world, tx, ty);
        ValueTask<WorldMutationOutcome> refusedTask = world.SubmitPlaceStructureAsync(Conn, buildTx, buildTy, StructureKind.WoodWall);
        world.StepFixedTick();
        WorldMutationOutcome refused = await refusedTask.ConfigureAwait(true);
        _ = refused.Status.Should().Be(OpStatus.Forbidden);

        // Enter with Tier 1 WoodHammer: WoodWall (T1) succeeds, StoneWall (T2) is Forbidden.
        byte[] invWithTier1Hammer = SerializeBag(
            new ItemSlot(StarterGameCatalog.WoodHammer, 1, 0UL, 120f),
            new ItemSlot(StarterGameCatalog.WoodLog, 10),
            new ItemSlot(StarterGameCatalog.StoneChunk, 10));
        world.TryEnterWorld(Conn, Character("WithWoodHammer", pos.X, pos.Y, invWithTier1Hammer)).Status.Should().Be(OpStatus.Ok);

        ValueTask<WorldMutationOutcome> stoneRefusedTask = world.SubmitPlaceStructureAsync(Conn, buildTx, buildTy, StructureKind.StoneWall);
        world.StepFixedTick();
        _ = (await stoneRefusedTask.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);

        ValueTask<WorldMutationOutcome> acceptedTask = world.SubmitPlaceStructureAsync(Conn, buildTx, buildTy, StructureKind.WoodWall);
        world.StepFixedTick();
        WorldMutationOutcome accepted = await acceptedTask.ConfigureAwait(true);
        _ = accepted.Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public void DeadPlayer_AllNonRespawnMutations_ReturnForbidden_AndActiveBuildJobIsCancelled()
    {
        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = CreateWorld(sink);
        EntitySpawnSnapshot mob = FindMonster(world, sink);

        Vector2 heroPos = new(mob.PositionX + 12f, mob.PositionY);
        int tx = (int)MathF.Floor(heroPos.X / TileSize);
        int ty = (int)MathF.Floor(heroPos.Y / TileSize);

        // Give the player wood logs and start a construction job before being killed.
        byte[] inv = SerializeBag(new ItemSlot(StarterGameCatalog.WoodLog, 10));
        CharacterRecord victim = Character("DoomedBuilder", heroPos.X, heroPos.Y, inv) with { CurrentHealth = 1f };
        world.TryEnterWorld(Conn, victim).Status.Should().Be(OpStatus.Ok);

        (int buildTx, int buildTy) = FindFreeAdjacentTile(world, tx, ty);
        world.TryPlaceStructure(Conn, buildTx, buildTy, StructureKind.WoodWall).Status.Should().Be(OpStatus.Ok);

        // Step until the adjacent monster kills the 1 HP player.
        bool died = false;
        for (int tick = 0; tick < 1_200; tick++)
        {
            world.StepFixedTick();
            if (world.IsPlayerDead(Conn))
            {
                died = true;
                break;
            }
        }

        _ = died.Should().BeTrue();
        int structuresAtDeath = sink.StructureChanges.Count;

        // Every direct world mutation refuses dead players.
        _ = world.TryPlaceStructure(Conn, buildTx, buildTy, StructureKind.WoodWall).Status.Should().Be(OpStatus.Forbidden);
        _ = world.TryHarvestProp(Conn, buildTx, buildTy).Status.Should().Be(OpStatus.Forbidden);
        _ = world.TryDemolishStructure(Conn, buildTx, buildTy).Status.Should().Be(OpStatus.Forbidden);
        _ = world.TryToggleDoor(Conn, buildTx, buildTy).Status.Should().Be(OpStatus.Forbidden);
        _ = world.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Forbidden);
        _ = world.TryCraftRecipe(Conn, 1, 1).Should().Be(OpStatus.Forbidden);
        _ = world.TryMoveInventorySlot(Conn, 0, 1).Should().Be(OpStatus.Forbidden);
        _ = world.TrySplitInventorySlot(Conn, 0, 1, 1).Should().Be(OpStatus.Forbidden);
        _ = world.TrySortInventory(Conn).Should().Be(OpStatus.Forbidden);
        _ = world.TryDestroyInventoryItem(Conn, 0, 1).Should().Be(OpStatus.Forbidden);
        _ = world.TryEnhanceInventoryItem(Conn, 0, 0).Status.Should().Be(OpStatus.Forbidden);
        _ = world.TryDropInventoryItem(Conn, 0, 1).Should().Be(OpStatus.Forbidden);
        _ = world.TryRepairItem(Conn, 0, 0, 1, RepairVenue.Station).Status.Should().Be(OpStatus.Forbidden);
        _ = world.TryAllocateCharacterPoint(Conn, PointAllocationKind.Attribute, 0, 1).Should().Be(OpStatus.Forbidden);

        // Active build job was cleared upon death and never completes while dead.
        for (int tick = 0; tick < 120; tick++)
        {
            world.StepFixedTick();
        }

        _ = sink.StructureChanges.Skip(structuresAtDeath).Should().NotContain(c => c.TileX == buildTx && c.TileY == buildTy);
    }

    [Fact]
    public void TryToggleDoor_BlockedBySolidWall_ReturnsOutOfRange()
    {
        AuthoritativeWorld world = CreateWorld(new RecordingOutboundSink());
        Vector2 pos = world.DefaultSpawnWorldPosition;
        world.TryEnterWorld(Conn, Character("DoorTester", pos.X, pos.Y, [])).Status.Should().Be(OpStatus.Ok);

        int tx = (int)MathF.Floor(pos.X / TileSize);
        int ty = (int)MathF.Floor(pos.Y / TileSize);
        int wallTx = tx + 1;
        int doorTx = tx + 2;

        world.StructureCatalog.TryGet(StructureKind.StoneWall, out StructureDefinition wallDef).Should().BeTrue();
        world.StructureCatalog.TryGet(StructureKind.WoodDoor, out StructureDefinition doorDef).Should().BeTrue();
        StructureTile wallTile = wallDef.CreateTile();
        StructureTile doorTile = doorDef.CreateTile();

        world.Chunks.Buildings.PlaceStructure(wallTx, ty, in wallTile);
        world.Chunks.Buildings.PlaceStructure(doorTx, ty, in doorTile);

        WorldMutationOutcome outcome = world.TryToggleDoor(Conn, doorTx, ty);
        _ = outcome.Status.Should().Be(OpStatus.OutOfRange, "a solid wall blocks line-of-sight to the door behind it");
    }

    [Fact]
    public async Task HandleTraderBatch_NullOrOversizedArrays_ReturnsInvalidWithoutCallingWorld()
    {
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            IWorldInventoryService world = Substitute.For<IWorldInventoryService>();
            IWorldTradeService trade = Substitute.For<IWorldTradeService>();
            _ = world.Trade.Returns(trade);
            ISessionTransportRegistry transports = Substitute.For<ISessionTransportRegistry>();
            _ = transports.ResolveLogicalConnectionId(Arg.Any<IConnection>()).Returns(Conn);

            ItemHandlers handlers = new(world, transports);
            using SynchronousConnection conn = new(Conn);

            List<TraderBatchResult> replies = [];
            IPacketSender sender = Substitute.For<IPacketSender>();
#pragma warning disable CA2012 // NSubstitute setup returns a fresh ValueTask inside lambda per invocation
            _ = sender.ReplyAsync(Arg.Any<IPacket>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    if (call.ArgAt<IPacket>(0) is TraderBatchResult result)
                    {
                        replies.Add(new TraderBatchResult
                        {
                            TraderNetworkId = result.TraderNetworkId,
                            Kind = result.Kind,
                            Status = result.Status,
                            Error = result.Error,
                            Line = result.Line,
                        });
                    }

                    return ValueTask.CompletedTask;
                });
#pragma warning restore CA2012

            // 1) Null arrays on SellBatch
            using TraderSellBatchRequest nullSell = new()
            {
                TraderNetworkId = 10UL,
                SlotIndices = null!,
                ItemIds = [1],
                Quantities = [1],
            };
            IPacketContext<TraderSellBatchRequest> nullSellCtx = Substitute.For<IPacketContext<TraderSellBatchRequest>>();
            _ = nullSellCtx.Packet.Returns(nullSell);
            _ = nullSellCtx.Sender.Returns(sender);
            _ = nullSellCtx.Connection.Returns(conn);
            await handlers.HandleTraderSellBatchAsync(nullSellCtx).ConfigureAwait(true);

            // 2) Oversized arrays on BuyBatch (> 16)
            using TraderBuyBatchRequest oversizedBuy = new()
            {
                TraderNetworkId = 10UL,
                StockSlots = new byte[17],
                ItemIds = new ushort[17],
                Quantities = new ushort[17],
            };
            IPacketContext<TraderBuyBatchRequest> bigBuyCtx = Substitute.For<IPacketContext<TraderBuyBatchRequest>>();
            _ = bigBuyCtx.Packet.Returns(oversizedBuy);
            _ = bigBuyCtx.Sender.Returns(sender);
            _ = bigBuyCtx.Connection.Returns(conn);
            await handlers.HandleTraderBuyBatchAsync(bigBuyCtx).ConfigureAwait(true);

            _ = replies.Should().HaveCount(2);
            _ = replies.Should().OnlyContain(r => r.Status == OpStatus.Invalid && r.Error == TradeBatchError.InvalidRequest);
            _ = trade.ReceivedCalls().Should().BeEmpty();
        }
        finally
        {
            PacketRegistry.Configure(null);
        }
    }

    private static AuthoritativeWorld CreateWorld(RecordingOutboundSink sink) =>
        new(
            1337UL,
            TileSize,
            0.0008f,
            30,
            Substitute.For<IChunkDeltaStore>(),
            Substitute.For<ICharacterStore>(),
            sink,
            entropy: TestGameplayEntropy.Create(1UL), time: new ManualClock());

    private static CharacterRecord Character(string name, float x, float y, byte[] invBlob) =>
        new(Guid.NewGuid(), Guid.NewGuid(), name, 1, default, x, y, 100f, 100f, 0, invBlob, DateTimeOffset.UnixEpoch);

    private static byte[] SerializeBag(params ItemSlot[] items)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < items.Length; i++)
        {
            bag.SetSlot(i, items[i]);
        }

        return InventoryBinaryCodec.Serialize(bag);
    }

    private static (int X, int Y) FindFreeAdjacentTile(AuthoritativeWorld world, int originX, int originY)
    {
        (int dx, int dy)[] offsets = [(0, 2), (0, -2), (-2, 0), (2, 2), (-2, -2), (1, 2), (-1, -2), (2, 1)];
        for (int i = 0; i < offsets.Length; i++)
        {
            int tx = originX + offsets[i].dx;
            int ty = originY + offsets[i].dy;
            if (!world.Chunks.TryGetPropAt(tx, ty, out _))
            {
                return (tx, ty);
            }
        }

        return (originX + 2, originY);
    }

    private static EntitySpawnSnapshot FindMonster(AuthoritativeWorld world, RecordingOutboundSink sink)
    {
        for (int probeX = 1; probeX <= 12; probeX++)
        {
            ulong probeConn = 7_000UL + (ulong)probeX;
            world.TryEnterWorld(probeConn, Character($"Probe{probeX}", ((probeX * 32) + 16) * TileSize, 16f * TileSize, [])).Status.Should().Be(OpStatus.Ok);
            world.StepFixedTick();
            EntitySpawnSnapshot? mob = sink.Spawns
                .Where(x => x.ConnectionId == probeConn && x.Snapshot.Kind == EntityKind.Monster && TestGround.IsFightable(world, x.Snapshot))
                .Select(x => (EntitySpawnSnapshot?)x.Snapshot)
                .FirstOrDefault();
            if (mob is not null)
            {
                _ = world.LeaveWorld(probeConn);
                return mob.Value;
            }

            _ = world.LeaveWorld(probeConn);
        }

        throw new InvalidOperationException("wilderness chunks should populate monsters");
    }
}
