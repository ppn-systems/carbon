// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Handlers.Maps;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building.C2S;
using Carbon.Host.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Memory.Objects;
using NSubstitute;
using Xunit;
using Carbon.Abstractions.Session;
using Carbon.Progression.Achievements;
using Carbon.Testing;

namespace Carbon.Host.Tests;

[Collection(PacketRegistryTestGroup.Name)]
public sealed class ConstructionPhase1BuildTests
{
    private const float TileSize = 32f;
    private const ulong Conn = 5_100UL;

    [Fact]
    public async Task PlaceBatch_ThreeWoodWalls_AutoContinuesBuildQueueUntilAllComplete()
    {
        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = CreateWorld(sink);
        AchievementProbe achievements = new();
        world.Shared.Achievements.Set(achievements.Ledger);
        Vector2 pos = world.DefaultSpawnWorldPosition;
        int tx = (int)MathF.Floor(pos.X / TileSize);
        int ty = (int)MathF.Floor(pos.Y / TileSize);

        byte[] inv = SerializeBag(
            new ItemSlot(StarterGameCatalog.WoodHammer, 1, 0UL, 120f),
            new ItemSlot(StarterGameCatalog.WoodLog, 20));
        CharacterRecord builder = Character("BatchBuilder", pos.X, pos.Y, inv);
        world.TryEnterWorld(Conn, builder).Status.Should().Be(OpStatus.Ok);

        (int X, int Y)[] line = FindThreeFreeAdjacentTiles(world, tx, ty);
        world.TryPlaceStructureBatch(Conn, line, StructureKind.WoodWall, StructureRotation.North, requireBuildTool: true)
            .Status.Should().Be(OpStatus.Ok);

        // WoodWall costs 120 work; 3 walls at 60 work/s = 6s = 180 ticks; step generously for exhaustion/regen.
        for (int tick = 0; tick < 600; tick++)
        {
            world.StepFixedTick();
        }

        foreach ((int lx, int ly) in line)
        {
            world.Chunks.Buildings.TryGetStructure(lx, ly, out StructureTile placed).Should().BeTrue();
            placed.Type.Should().Be(StructureKind.WoodWall);
        }
        (await achievements.CountAsync(builder.Id, AchievementCounter.Built).ConfigureAwait(true)).Should().Be(3U);
    }

    [Fact]
    public async Task PlaceStructure_WithEastRotation_StoresRotatedFootprintAndRecord()
    {
        AuthoritativeWorld world = CreateWorld(new RecordingOutboundSink());
        Vector2 pos = world.DefaultSpawnWorldPosition;
        int tx = (int)MathF.Floor(pos.X / TileSize);
        int ty = (int)MathF.Floor(pos.Y / TileSize);

        byte[] inv = SerializeBag(
            new ItemSlot(StarterGameCatalog.WoodHammer, 1, 0UL, 120f),
            new ItemSlot(StarterGameCatalog.WoodLog, 20));
        world.TryEnterWorld(Conn, Character("Rotator", pos.X, pos.Y, inv)).Status.Should().Be(OpStatus.Ok);

        (int ax, int ay) = FindFreeAdjacentFootprint(world, tx, ty, width: 1, height: 2);
        ValueTask<WorldMutationOutcome> task = world.SubmitPlaceStructureAsync(Conn, ax, ay, StructureKind.Workbench, StructureRotation.East);
        world.StepFixedTick();
        (await task.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);

        // Workbench unrotated is 2x1, so East rotation occupies 1x2: (ax, ay) and (ax, ay + 1).
        for (int tick = 0; tick < 200; tick++)
        {
            world.StepFixedTick();
        }

        world.Chunks.Buildings.TryGetStructure(ax, ay, out StructureTile top).Should().BeTrue();
        world.Chunks.Buildings.TryGetStructure(ax, ay + 1, out StructureTile bottom).Should().BeTrue();
        top.Type.Should().Be(StructureKind.Workbench);
        bottom.Type.Should().Be(StructureKind.Workbench);
        world.Chunks.Records.TryGetRecord(ax, ay + 1, out StructureRecord rec).Should().BeTrue();
        rec.Rotation.Should().Be(StructureRotation.East);
        rec.AnchorOffsetY.Should().Be(1);
    }

    [Fact]
    public async Task BuildingHandlers_StructurePlaceBatch_RejectsOversizedWithoutCallingWorld()
    {
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            IWorldBuildingService world = Substitute.For<IWorldBuildingService>();
            ISessionTransportRegistry transports = Substitute.For<ISessionTransportRegistry>();
            _ = transports.ResolveLogicalConnectionId(Arg.Any<IConnection>()).Returns(Conn);

            IConnectionPort<IWorldBuildingService> building = Substitute.For<IConnectionPort<IWorldBuildingService>>();
            _ = building.Resolve(Arg.Any<ulong>()).Returns(world);
            BuildingHandlers handlers = new(building, Substitute.For<IWorldBuildRightsService>(), transports);
            using SynchronousConnection conn = new(Conn);

            List<OpStatus> statuses = [];
            IPacketSender sender = Substitute.For<IPacketSender>();
#pragma warning disable CA2012
            _ = sender.ReplyAsync(Arg.Any<IPacket>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    if (call.ArgAt<IPacket>(0) is MutationResult mr)
                    {
                        statuses.Add(mr.Status);
                    }

                    return ValueTask.CompletedTask;
                });
#pragma warning restore CA2012

            using MapStructurePlaceBatch req = new()
            {
                TileXs = new int[MapStructurePlaceBatch.MaxTiles + 1],
                TileYs = new int[MapStructurePlaceBatch.MaxTiles + 1],
                StructureType = (byte)StructureKind.WoodWall,
                Rotation = (byte)StructureRotation.North,
            };
            IPacketContext<MapStructurePlaceBatch> ctx = Substitute.For<IPacketContext<MapStructurePlaceBatch>>();
            _ = ctx.Packet.Returns(req);
            _ = ctx.Sender.Returns(sender);
            _ = ctx.Connection.Returns(conn);

            await handlers.HandleStructurePlaceBatchAsync(ctx).ConfigureAwait(true);

            statuses.Should().Equal(OpStatus.Invalid);
            _ = world.ReceivedCalls().Should().BeEmpty();
        }
        finally
        {
            PacketRegistry.Configure(null);
        }
    }

    private static AuthoritativeWorld CreateWorld(RecordingOutboundSink sink) =>
        TestWorld.Create(sink, d => d with
        {
            TileSize = TileSize,
            Entropy = TestGameplayEntropy.Create(1UL),
        });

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

    private static (int X, int Y)[] FindThreeFreeAdjacentTiles(AuthoritativeWorld world, int cx, int cy)
    {
        for (int dy = -2; dy <= 2; dy++)
        {
            if (dy == 0)
            {
                continue;
            }

            bool ok = true;
            for (int dx = -1; dx <= 1; dx++)
            {
                if (!world.Chunks.Props.TryGetPropAt(cx + dx, cy + dy, out _) && !world.Chunks.Buildings.TryGetStructure(cx + dx, cy + dy, out _))
                {
                    continue;
                }

                ok = false;
                break;
            }

            if (ok)
            {
                return [(cx - 1, cy + dy), (cx, cy + dy), (cx + 1, cy + dy)];
            }
        }

        return [(cx - 1, cy + 1), (cx, cy + 1), (cx + 1, cy + 1)];
    }

    private static (int X, int Y) FindFreeAdjacentFootprint(AuthoritativeWorld world, int cx, int cy, int width, int height)
    {
        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                bool clear = true;
                for (int y = 0; y < height && clear; y++)
                {
                    for (int x = 0; x < width && clear; x++)
                    {
                        if (world.Chunks.Props.TryGetPropAt(cx + dx + x, cy + dy + y, out _) ||
                            world.Chunks.Buildings.TryGetStructure(cx + dx + x, cy + dy + y, out _))
                        {
                            clear = false;
                        }
                    }
                }

                if (clear)
                {
                    return (cx + dx, cy + dy);
                }
            }
        }

        return (cx + 1, cy);
    }
}
