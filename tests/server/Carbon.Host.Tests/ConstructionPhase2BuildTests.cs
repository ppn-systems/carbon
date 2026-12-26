// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Handlers.Maps;
using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Construction;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.C2S;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Memory.Objects;
using NSubstitute;
using Xunit;
using Carbon.Abstractions.Session;
using Carbon.Testing;

namespace Carbon.Host.Tests;

[Collection(PacketRegistryTestGroup.Name)]
public sealed class ConstructionPhase2BuildTests
{
    private const float TileSize = 32f;
    private const ulong BuilderConn = 9101UL;
    private static readonly Guid s_builderId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    [Fact]
    public void DoorAutomation_OpensOnApproach_ClosesAfterDelay_AndRespectsHoldOpen()
    {
        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = CreateEmptyWorld(sink);
        EnterPlayer(world, "DoorUser", []);
        Vector2 spawnPos = world.DefaultSpawnWorldPosition;
        int tx = (int)MathF.Floor(spawnPos.X / TileSize);
        int ty = (int)MathF.Floor(spawnPos.Y / TileSize);
        int doorTx = tx;
        int doorTy = ty + 1;

        world.StructureCatalog.TryGet(StructureKind.WoodDoor, out StructureDefinition doorDef).Should().BeTrue();
        StructureTile closedDoor = doorDef.CreateTile();
        world.Chunks.Buildings.PlaceStructure(doorTx, doorTy, in closedDoor);

        // 1. Stepping a tick while player is adjacent (~1 tile away) auto-opens Closed door to DoorState.Open.
        world.StepFixedTick();
        world.Chunks.Buildings.TryGetStructure(doorTx, doorTy, out StructureTile afterApproach).Should().BeTrue();
        afterApproach.DoorState.Should().Be(DoorState.Open);

        // 2. The key closes the open door; pressed again it pins it HoldOpen, which skips auto-close.
        world.TryToggleDoor(BuilderConn, doorTx, doorTy).Status.Should().Be(OpStatus.Ok);
        world.TryToggleDoor(BuilderConn, doorTx, doorTy).Status.Should().Be(OpStatus.Ok);
        world.Chunks.Buildings.TryGetStructure(doorTx, doorTy, out StructureTile held).Should().BeTrue();
        held.DoorState.Should().Be(DoorState.HoldOpen);

        DoorAutomationService automation = new();
        for (int i = 0; i < 120; i++)
        {
            automation.StepTick(
                world.Chunks.Buildings,
                world.Chunks.Construction,
                new BuildPermissionTable(),
                world.StructureCatalog,
                TileSize,
                ReadOnlySpan<DoorActor>.Empty,
                static (_, _) => false,
                static (_, _) => { });
        }

        world.Chunks.Buildings.TryGetStructure(doorTx, doorTy, out StructureTile stillHeld).Should().BeTrue();
        stillHeld.DoorState.Should().Be(DoorState.HoldOpen);

        // 3. Auto-open when actor approaches an isolated automation loop, then auto-close after actors move away.
        int autoDoorTx = tx + 2;
        int autoDoorTy = ty + 2;
        world.Chunks.Buildings.PlaceStructure(autoDoorTx, autoDoorTy, in closedDoor);
        DoorActor[] nearby = [new DoorActor(123UL, autoDoorTx, autoDoorTy - 1, (autoDoorTx + 0.5f) * TileSize, (autoDoorTy - 0.5f) * TileSize)];
        automation.StepTick(
            world.Chunks.Buildings,
            world.Chunks.Construction,
            new BuildPermissionTable(),
            world.StructureCatalog,
            TileSize,
            nearby,
            static (_, _) => false,
            static (_, _) => { });
        world.Chunks.Buildings.TryGetStructure(autoDoorTx, autoDoorTy, out StructureTile autoOpened).Should().BeTrue();
        autoOpened.DoorState.Should().Be(DoorState.Open);

        for (int i = 0; i < 100; i++)
        {
            automation.StepTick(
                world.Chunks.Buildings,
                world.Chunks.Construction,
                new BuildPermissionTable(),
                world.StructureCatalog,
                TileSize,
                ReadOnlySpan<DoorActor>.Empty,
                static (_, _) => false,
                static (_, _) => { });
        }

        world.Chunks.Buildings.TryGetStructure(autoDoorTx, autoDoorTy, out StructureTile autoClosed).Should().BeTrue();
        autoClosed.DoorState.Should().Be(DoorState.Closed);

        // 4. Closed doors never auto-open while a hostile monster is nearby.
        automation.StepTick(
            world.Chunks.Buildings,
            world.Chunks.Construction,
            new BuildPermissionTable(),
            world.StructureCatalog,
            TileSize,
            nearby,
            static (_, _) => false,
            static (_, _) => { },
            isHostileNearDoor: (x, y) => x == autoDoorTx && y == autoDoorTy);
        world.Chunks.Buildings.TryGetStructure(autoDoorTx, autoDoorTy, out StructureTile guardedClosed).Should().BeTrue();
        guardedClosed.DoorState.Should().Be(DoorState.Closed);
    }

    [Fact]
    public void TryRepairAndTryUninstallStructure_WorkAuthoritativelyInWorld()
    {
        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = CreateEmptyWorld(sink);

        EnterPlayer(
            world,
            "HandyBuilder",
            new ItemSlot(StarterGameCatalog.WoodHammer, 1, 0UL, 120f),
            new ItemSlot(StarterGameCatalog.WoodLog, 30));

        Vector2 pos = world.DefaultSpawnWorldPosition;
        int originX = (int)MathF.Floor(pos.X / TileSize);
        int originY = (int)MathF.Floor(pos.Y / TileSize);

        // 1. Place and complete a WoodWall through authoritative placement + tick progression, then damage & repair it.
        (int wallX, int wallY) = FindValidTile(world, originX, originY, StructureKind.WoodWall);
        world.TryPlaceStructure(BuilderConn, wallX, wallY, StructureKind.WoodWall).Status.Should().Be(OpStatus.Ok);
        for (int i = 0; i < 160; i++)
        {
            world.StepFixedTick();
        }

        world.Chunks.Buildings.TryGetStructure(wallX, wallY, out StructureTile builtWall).Should().BeTrue();
        builtWall.Type.Should().Be(StructureKind.WoodWall);
        world.Chunks.Buildings.ApplyDamage(wallX, wallY, 40f, out StructureTile damaged).Should().BeTrue();
        damaged.CurrentDurability.Should().BeLessThan(damaged.MaxDurability);

        world.TryRepairStructure(BuilderConn, wallX, wallY).Status.Should().Be(OpStatus.Ok);
        for (int i = 0; i < 120; i++)
        {
            world.StepFixedTick();
        }

        world.Chunks.Buildings.TryGetStructure(wallX, wallY, out StructureTile repaired).Should().BeTrue();
        repaired.CurrentDurability.Should().Be(repaired.MaxDurability);

        // 2. Place and complete a minifiable Workbench (2x1), then uninstall it and verify full material refund without kit creation.
        (int benchX, int benchY) = FindValidTile(world, originX, originY, StructureKind.Workbench);
        world.TryPlaceStructure(BuilderConn, benchX, benchY, StructureKind.Workbench, StructureRotation.North).Status.Should().Be(OpStatus.Ok);
        for (int i = 0; i < 180; i++)
        {
            world.StepFixedTick();
        }

        world.Chunks.Buildings.TryGetStructure(benchX, benchY, out StructureTile builtBench).Should().BeTrue();
        builtBench.Type.Should().Be(StructureKind.Workbench);

        int logsBeforeUninstall = sink.SlotChanges.Last(s => s.ConnectionId == BuilderConn && s.ItemId == StarterGameCatalog.WoodLog).Quantity;

        world.TryUninstallStructure(BuilderConn, benchX, benchY).Status.Should().Be(OpStatus.Ok);
        world.StepFixedTick();
        world.Chunks.Buildings.TryGetStructure(benchX, benchY, out _).Should().BeFalse();

        int logsAfterUninstall = sink.SlotChanges.Last(s => s.ConnectionId == BuilderConn && s.ItemId == StarterGameCatalog.WoodLog).Quantity;
        logsAfterUninstall.Should().Be(logsBeforeUninstall + 6);
    }

    [Fact]
    public async Task BuildingHandlers_StructureRepairAndUninstall_SubmitToWorldService()
    {
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            IWorldBuildingService world = Substitute.For<IWorldBuildingService>();
#pragma warning disable CA2012
            _ = world.SubmitRepairStructureAsync(42UL, 3, 4).Returns(_ => ValueTask.FromResult(new WorldMutationOutcome(OpStatus.Ok, 11U)));
            _ = world.SubmitUninstallStructureAsync(42UL, 5, 6).Returns(_ => ValueTask.FromResult(new WorldMutationOutcome(OpStatus.Ok, 12U)));
#pragma warning restore CA2012

            ISessionTransportRegistry transports = Substitute.For<ISessionTransportRegistry>();
            IConnection conn = Substitute.For<IConnection>();
            _ = transports.ResolveLogicalConnectionId(conn).Returns(42UL);
            IPacketSender sender = Substitute.For<IPacketSender>();

            IConnectionPort<IWorldBuildingService> building = Substitute.For<IConnectionPort<IWorldBuildingService>>();
            _ = building.Resolve(Arg.Any<ulong>()).Returns(world);
            BuildingHandlers handlers = new(building, Substitute.For<IWorldBuildRightsService>(), transports);

            IPacketContext<MapStructureRepair> repairCtx = Substitute.For<IPacketContext<MapStructureRepair>>();
            using MapStructureRepair repairPkt = new() { TileX = 3, TileY = 4 };
            _ = repairCtx.Packet.Returns(repairPkt);
            _ = repairCtx.Connection.Returns(conn);
            _ = repairCtx.Sender.Returns(sender);
            await handlers.HandleStructureRepairAsync(repairCtx).ConfigureAwait(true);

            IPacketContext<MapStructureUninstall> uninstallCtx = Substitute.For<IPacketContext<MapStructureUninstall>>();
            using MapStructureUninstall uninstallPkt = new() { TileX = 5, TileY = 6 };
            _ = uninstallCtx.Packet.Returns(uninstallPkt);
            _ = uninstallCtx.Connection.Returns(conn);
            _ = uninstallCtx.Sender.Returns(sender);
            await handlers.HandleStructureUninstallAsync(uninstallCtx).ConfigureAwait(true);

#pragma warning disable CA2012
            _ = world.Received(1).SubmitRepairStructureAsync(42UL, 3, 4);
            _ = world.Received(1).SubmitUninstallStructureAsync(42UL, 5, 6);
#pragma warning restore CA2012
        }
        finally
        {
            PacketRegistry.Configure(null!);
        }
    }

    private static AuthoritativeWorld CreateEmptyWorld(RecordingOutboundSink sink) =>
        TestWorld.Create(sink, d => d with
        {
            TileSize = TileSize,
            Entropy = TestGameplayEntropy.Create(1337UL),
        });

    private static void EnterPlayer(AuthoritativeWorld world, string name, params ItemSlot[] items)
    {
        Vector2 spawnPos = world.DefaultSpawnWorldPosition;
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < items.Length; i++)
        {
            bag.SetSlot(i, items[i]);
        }

        CharacterRecord record = new(
            s_builderId,
            Guid.NewGuid(),
            name,
            1,
            default,
            spawnPos.X,
            spawnPos.Y,
            100f,
            100f,
            SelectedHotbarSlot: 0,
            InventoryBinaryCodec.Serialize(bag),
            DateTimeOffset.UnixEpoch);
        world.TryEnterWorld(BuilderConn, record).Status.Should().Be(OpStatus.Ok);
    }

    private static (int X, int Y) FindValidTile(AuthoritativeWorld world, int originX, int originY, StructureKind type)
    {
        ConstructionEngine checker = ConstructionEngine.ForWorld(world.Chunks, world.StructureCatalog, new BuildPermissionTable());
        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                int tx = originX + dx;
                int ty = originY + dy;
                if (checker.Placement.Validate(tx, ty, type, StructureRotation.North) == BuildOutcomeCode.Ok)
                {
                    return (tx, ty);
                }
            }
        }

        throw new InvalidOperationException($"No clear tile found near spawn for {type}.");
    }

    [Fact]
    public void DamageStructureFromMonster_ReplicatesIsDamagedTrue_WhilePlacementKeepsIsDamagedFalse()
    {
        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = CreateEmptyWorld(sink);
        EnterPlayer(
            world,
            "WallOwner",
            new ItemSlot(StarterGameCatalog.WoodHammer, 1, 0UL, 120f),
            new ItemSlot(StarterGameCatalog.WoodLog, 30));
        Vector2 spawnPos = world.DefaultSpawnWorldPosition;
        int tx = (int)MathF.Floor(spawnPos.X / TileSize);
        int ty = (int)MathF.Floor(spawnPos.Y / TileSize);
        (int wallX, int wallY) = FindValidTile(world, tx, ty, StructureKind.WoodWall);

        world.TryPlaceStructure(BuilderConn, wallX, wallY, StructureKind.WoodWall).Status.Should().Be(OpStatus.Ok);
        for (int i = 0; i < 160; i++)
        {
            world.StepFixedTick();
        }

        sink.StructureDamageChanges.Should().Contain(x => x.TileX == wallX && x.TileY == wallY && !x.IsDamaged);
        sink.StructureDamageChanges.Clear();

        world.Building.DamageStructureFromMonster(wallX, wallY, 25f).Should().Be(BuildOutcomeCode.Ok);
        world.StepFixedTick();

        sink.StructureDamageChanges.Should().ContainSingle(x => x.TileX == wallX && x.TileY == wallY && x.IsDamaged);
    }
}
