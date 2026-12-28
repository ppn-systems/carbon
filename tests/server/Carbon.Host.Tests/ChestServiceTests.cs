// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Building;
using Carbon.Simulation.ECS.Components;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Serialization;
using Carbon.Items.Sockets;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Server-authoritative 27-slot single and 54-slot double storage chests (ADR-072): open, deposit/withdraw (auto &amp;
/// targeted, stackable &amp; gear), multi-viewer broadcast, build permission checks, persistence across restarts, and
/// immediate demolition/destruction loot spill.
/// </summary>
public sealed class ChestServiceTests
{
    private const ulong OwnerConn = 801UL;
    private const ulong GuestConn = 802UL;
    private const ushort WoodLogBagSlot = 0;
    private const ushort SwordBagSlot = 1;
    private const ushort ExtraLogBagSlot = 2;

    [Fact]
    public async Task Chest_OpenDepositWithdraw_PreservesStackablesAndGearMetadata()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPlayerAsync(
            OwnerConn,
            f.OwnerCharId,
            "ChestOwner",
            bag =>
            {
                bag.SetSlot(WoodLogBagSlot, new ItemSlot(f.WoodLog, 10, FreshnessSeconds: 45.5f));
                bag.SetSlot(SwordBagSlot, new ItemSlot(
                    f.WoodSword,
                    1,
                    InstanceId: 444555UL,
                    Durability: 82.5f,
                    UpgradeLevel: 6,
                    Enchantments: new ItemEnchantments(0x0301_0204UL, 2),
                    Sockets: new ItemSockets(0xFF01)));
                bag.SetSlot(ExtraLogBagSlot, new ItemSlot(f.WoodLog, 5, FreshnessSeconds: 20f));
            }).ConfigureAwait(true);

        (await f.OpenAsync(OwnerConn, f.ChestX, f.ChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.Sink.ChestStatuses.Should().ContainSingle(x => x.ConnectionId == OwnerConn && x.Status.Status == OpStatus.Ok && x.Status.Capacity == 27);

        // Auto-put stackable wood logs -> lands in slot 0; put extra logs to slot 0 -> merges to 15.
        (await f.PutAsync(OwnerConn, f.ChestX, f.ChestY, byte.MaxValue, WoodLogBagSlot, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.PutAsync(OwnerConn, f.ChestX, f.ChestY, 0, ExtraLogBagSlot, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        // Targeted put enchanted/upgraded sword into last single-chest slot (26).
        (await f.PutAsync(OwnerConn, f.ChestX, f.ChestY, 26, SwordBagSlot, 0, (ushort)f.WoodSword).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        ChestState stored = f.Chest(f.ChestX, f.ChestY)!;
        stored.GetSlot(0).ItemId.Should().Be((ushort)f.WoodLog);
        stored.GetSlot(0).Quantity.Should().Be(15);

        StoredItemSlot storedSword = stored.GetSlot(26);
        storedSword.ItemId.Should().Be((ushort)f.WoodSword);
        storedSword.Quantity.Should().Be(1);
        storedSword.InstanceId.Should().Be(444555UL);
        storedSword.Durability.Should().Be(82.5f);
        storedSword.UpgradeLevel.Should().Be(6);
        storedSword.EnchantLines.Should().Be(0x0301_0204UL);
        storedSword.EnchantCount.Should().Be(2);
        storedSword.Sockets.Should().Be(0xFF01);

        // Putting another item into occupied slot 26 is refused cleanly.
        (await f.TakeAsync(OwnerConn, f.ChestX, f.ChestY, 0, WoodLogBagSlot, 3, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.PutAsync(OwnerConn, f.ChestX, f.ChestY, 26, WoodLogBagSlot, 1, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Conflict);

        // Auto-withdraw enchanted sword back into bag and verify metadata survives.
        (await f.TakeAsync(OwnerConn, f.ChestX, f.ChestY, 26, ushort.MaxValue, 0, (ushort)f.WoodSword).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        ItemSlot returnedSword = f.FindBagItem(OwnerConn, f.WoodSword);
        returnedSword.InstanceId.Should().Be(444555UL);
        returnedSword.Durability.Should().Be(82.5f);
        returnedSword.UpgradeLevel.Should().Be(6);
        returnedSword.Enchantments.Should().Be(new ItemEnchantments(0x0301_0204UL, 2));
        returnedSword.Sockets.Should().Be(new ItemSockets(0xFF01));
    }

    [Fact]
    public async Task Chest_Transfer_RejectsWhenBagTargetOccupied_AndBroadcastsToAllViewers()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPlayerAsync(
            OwnerConn,
            f.OwnerCharId,
            "ViewerOne",
            bag =>
            {
                bag.SetSlot(WoodLogBagSlot, new ItemSlot(f.WoodLog, 12));
                bag.SetSlot(SwordBagSlot, new ItemSlot(f.WoodSword, 1, Durability: 50f));
            }).ConfigureAwait(true);
        await f.EnterPlayerAsync(GuestConn, f.GuestCharId, "ViewerTwo", _ => { }).ConfigureAwait(true);

        f.PlaceVillageChest(f.ChestX + 2, f.ChestY);
        int chestX = f.ChestX + 2;
        int chestY = f.ChestY;

        (await f.OpenAsync(OwnerConn, chestX, chestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.OpenAsync(GuestConn, chestX, chestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.Sink.ChestStatuses.Clear();

        (await f.PutAsync(OwnerConn, chestX, chestY, 0, WoodLogBagSlot, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.Sink.ChestStatuses.Should().Contain(x => x.ConnectionId == OwnerConn && x.Status.Primary!.GetSlot(0).Quantity == 12);
        f.Sink.ChestStatuses.Should().Contain(x => x.ConnectionId == GuestConn && x.Status.Primary!.GetSlot(0).Quantity == 12,
            "second viewer receives updated chest contents on transfer");

        // Targeted withdraw onto occupied SwordBagSlot fails with Conflict and leaves chest intact.
        (await f.TakeAsync(OwnerConn, chestX, chestY, 0, SwordBagSlot, 5, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Conflict);
        f.Chest(chestX, chestY)!.GetSlot(0).Quantity.Should().Be(12);
    }

    [Fact]
    public async Task Chest_Open_BlocksThroughWallAndFromOutsideHouse_AllowsInSameRoom()
    {
        using Fixture f = await Fixture.CreateAsync(placeChest: false).ConfigureAwait(true);
        await f.EnterPlayerAsync(OwnerConn, f.OwnerCharId, "DoorGuard", _ => { }).ConfigureAwait(true);

        int sx = f.SpawnX;
        int sy = f.SpawnY;
        int houseChestX = sx;
        int houseChestY = sy - 3;

        for (int x = sx - 1; x <= sx + 1; x++)
        {
            f.World.Chunks.Buildings.ForcePlaceStructure(x, sy - 4, StructureKind.WoodWall);
            f.World.Chunks.Buildings.ForcePlaceStructure(x, sy - 2, StructureKind.WoodWall);
        }

        f.World.Chunks.Buildings.ForcePlaceStructure(sx - 1, sy - 3, StructureKind.WoodWall);
        f.World.Chunks.Buildings.ForcePlaceStructure(sx + 1, sy - 3, StructureKind.WoodWall);
        f.World.Chunks.Buildings.ForcePlaceStructure(sx, sy - 2, StructureKind.WoodDoor);
        f.PlaceVillageChest(houseChestX, houseChestY);

        // Player stands outside the house (3 tiles south of chest): blocked when door is closed AND when door is open.
        (await f.OpenAsync(OwnerConn, houseChestX, houseChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.OutOfRange);
        f.World.Chunks.Buildings.SetDoorState(sx, sy - 2, DoorState.Open, out _).Should().BeTrue();
        (await f.OpenAsync(OwnerConn, houseChestX, houseChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.OutOfRange);

        // Unobstructed chest in the player's own area opens normally.
        int openChestX = sx + 1;
        int openChestY = sy;
        f.PlaceVillageChest(openChestX, openChestY);
        (await f.OpenAsync(OwnerConn, openChestX, openChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task Chest_Permissions_EnforceOwnerAndBuildGrant_WhileVillageChestsArePublic()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPlayerAsync(
            OwnerConn,
            f.OwnerCharId,
            "PlotOwner",
            bag => bag.SetSlot(WoodLogBagSlot, new ItemSlot(f.WoodLog, 6))).ConfigureAwait(true);
        await f.EnterPlayerAsync(
            GuestConn,
            f.GuestCharId,
            "Visitor",
            bag => bag.SetSlot(WoodLogBagSlot, new ItemSlot(f.WoodLog, 4))).ConfigureAwait(true);

        // Player-owned chest denies unauthorized guest, allows after Grant.
        f.SetChestOwner(f.ChestX, f.ChestY, StructureOwners.OwnerIdOf(f.OwnerCharId));
        (await f.OpenAsync(GuestConn, f.ChestX, f.ChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Forbidden);
        (await f.PutAsync(GuestConn, f.ChestX, f.ChestY, 0, WoodLogBagSlot, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Forbidden);

        f.World.TryUpdateBuildPermission(OwnerConn, "Visitor", allow: true).Should().Be(OpStatus.Ok);
        (await f.OpenAsync(GuestConn, f.ChestX, f.ChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.PutAsync(GuestConn, f.ChestX, f.ChestY, 0, WoodLogBagSlot, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        // Village-generated chest is publicly accessible without grants.
        int villageChestX = f.ChestX + 2;
        int villageChestY = f.ChestY;
        f.PlaceVillageChest(villageChestX, villageChestY);
        (await f.OpenAsync(GuestConn, villageChestX, villageChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
    }

    [Theory]
    [OnEachProvider]
    public async Task Chest_ContentsSurviveSaveAndRestart(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        int chestX;
        int chestY;
        uint woodLogId;
        using (Fixture first = await Fixture.CreateAsync(database).ConfigureAwait(true))
        {
            await first.EnterPlayerAsync(
                OwnerConn,
                first.OwnerCharId,
                "Saver",
                bag =>
                {
                    bag.SetSlot(WoodLogBagSlot, new ItemSlot(first.WoodLog, 9));
                    bag.SetSlot(SwordBagSlot, new ItemSlot(first.WoodSword, 1, InstanceId: 5UL, Durability: 60f, Sockets: new ItemSockets(0x0D02)));
                }).ConfigureAwait(true);
            (await first.PutAsync(OwnerConn, first.ChestX, first.ChestY, 3, WoodLogBagSlot, 0, (ushort)first.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
            (await first.PutAsync(OwnerConn, first.ChestX, first.ChestY, 4, SwordBagSlot, 0, (ushort)first.WoodSword).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
            await first.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            chestX = first.ChestX;
            chestY = first.ChestY;
            woodLogId = first.WoodLog;
        }

        using Fixture second = await Fixture.CreateAsync(database, placeChest: false).ConfigureAwait(true);
        second.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(chestX), Chunk2D.ToChunkCoord(chestY), out ChunkDelta? delta).Should().BeTrue();
        delta!.Contents.TryGetChest(Chunk2D.ToLocalCoord(chestX), Chunk2D.ToLocalCoord(chestY), out ChestState? loaded).Should().BeTrue();
        loaded!.GetSlot(3).ItemId.Should().Be((ushort)woodLogId);
        loaded.GetSlot(3).Quantity.Should().Be(9);
        loaded.GetSlot(4).Sockets.Should().Be(0x0D02);
    }

    [Fact]
    public async Task Chest_Demolition_SpillsContentsAsGroundLootAndClearsState()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPlayerAsync(
            OwnerConn,
            f.OwnerCharId,
            "Demolisher",
            bag =>
            {
                bag.SetSlot(WoodLogBagSlot, new ItemSlot(f.WoodLog, 8));
                bag.SetSlot(SwordBagSlot, new ItemSlot(f.WoodSword, 1, InstanceId: 991UL, Durability: 60f, UpgradeLevel: 3));
            }).ConfigureAwait(true);

        f.SetChestOwner(f.ChestX, f.ChestY, StructureOwners.OwnerIdOf(f.OwnerCharId));
        (await f.OpenAsync(OwnerConn, f.ChestX, f.ChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.PutAsync(OwnerConn, f.ChestX, f.ChestY, 0, WoodLogBagSlot, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.PutAsync(OwnerConn, f.ChestX, f.ChestY, 5, SwordBagSlot, 0, (ushort)f.WoodSword).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        f.Sink.Spawns.Clear();
        f.Sink.ChestStatuses.Clear();

        f.World.TryDemolishStructure(OwnerConn, f.ChestX, f.ChestY).Status.Should().Be(OpStatus.Ok);
        for (int t = 0; t < 60 && f.World.Chunks.Buildings.TryGetStructure(f.ChestX, f.ChestY, out StructureTile st) && st.Type == StructureKind.WoodChest; t++)
        {
            f.Step(1);
        }

        (f.World.Chunks.Buildings.TryGetStructure(f.ChestX, f.ChestY, out StructureTile after) && after.Type == StructureKind.WoodChest)
            .Should().BeFalse("chest finishes deconstruction");
        f.Chest(f.ChestX, f.ChestY).Should().BeNull("demolished chest spills immediately when deconstruction completes without waiting for periodic sweep");
        f.Sink.ChestStatuses.Should().Contain(x => x.ConnectionId == OwnerConn && x.Status.Status == OpStatus.NotFound,
            "open viewers are notified immediately when their chest is demolished");

        List<EntitySpawnSnapshot> drops = [.. f.Sink.Spawns
            .Where(s => s.ConnectionId == OwnerConn && s.Snapshot.Kind == EntityKind.LootDrop)
            .Select(s => s.Snapshot)];
        drops.Should().Contain(d => d.ArchetypeId == f.WoodLog && d.LootCount == 8);
        drops.Should().Contain(d => d.ArchetypeId == f.WoodSword && d.LootCount == 1);
    }

    [Theory]
    [OnEachProvider]
    public async Task Chest_DoubleChest_PairsAdjacentTiles_SyncsBothHalves_AndPersistsAcrossRestart(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        int leftX;
        int rightX;
        int y;
        uint woodLogId;
        uint woodSwordId;
        using (Fixture f = await Fixture.CreateAsync(database).ConfigureAwait(true))
        {
            leftX = f.ChestX;
            rightX = f.ChestX + 1;
            y = f.ChestY;
            woodLogId = f.WoodLog;
            woodSwordId = f.WoodSword;

            f.PlacePlayerChest(leftX, y, f.OwnerCharId);
            f.PlacePlayerChest(rightX, y, f.OwnerCharId);

            await f.EnterPlayerAsync(
                OwnerConn,
                f.OwnerCharId,
                "LeftViewer",
                bag => bag.SetSlot(WoodLogBagSlot, new ItemSlot(f.WoodLog, 14))).ConfigureAwait(true);
            await f.EnterPlayerAsync(
                GuestConn,
                f.GuestCharId,
                "RightViewer",
                bag => bag.SetSlot(SwordBagSlot, new ItemSlot(f.WoodSword, 1, Durability: 75f))).ConfigureAwait(true);

            f.World.TryUpdateBuildPermission(OwnerConn, "RightViewer", allow: true).Should().Be(OpStatus.Ok);

            (await f.OpenAsync(OwnerConn, leftX, y, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
            (await f.OpenAsync(GuestConn, rightX, y, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
            f.Sink.ChestStatuses.Should().Contain(x => x.ConnectionId == OwnerConn && x.Status.TileX == leftX && x.Status.Capacity == 54);
            f.Sink.ChestStatuses.Should().Contain(x => x.ConnectionId == GuestConn && x.Status.TileX == rightX && x.Status.Capacity == 54);

            f.Sink.ChestStatuses.Clear();
            (await f.PutAsync(OwnerConn, leftX, y, 0, WoodLogBagSlot, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
            (await f.PutAsync(GuestConn, rightX, y, 53, SwordBagSlot, 0, (ushort)f.WoodSword).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

            // Viewer watching the right half receives its own tile coordinate with both halves populated.
            f.Sink.ChestStatuses.Should().Contain(x =>
                x.ConnectionId == GuestConn &&
                x.Status.TileX == rightX &&
                x.Status.Capacity == 54 &&
                x.Status.Primary != null &&
                x.Status.Primary.GetSlot(0).Quantity == 14 &&
                x.Status.Secondary != null &&
                x.Status.Secondary.GetSlot(26).ItemId == (ushort)f.WoodSword);

            await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        }

        using Fixture reloaded = await Fixture.CreateAsync(database, placeChest: false).ConfigureAwait(true);
        reloaded.Chest(leftX, y)!.GetSlot(0).ItemId.Should().Be((ushort)woodLogId);
        reloaded.Chest(leftX, y)!.GetSlot(0).Quantity.Should().Be(14);
        reloaded.Chest(rightX, y)!.GetSlot(26).ItemId.Should().Be((ushort)woodSwordId);
    }

    [Fact]
    public async Task Chest_DoubleChest_BreakOneHalf_SpillsBrokenHalfOnlyAndShrinksPartnerLive()
    {
        using Fixture f = await Fixture.CreateAsync(placeChest: false).ConfigureAwait(true);
        int leftX = f.SpawnX;
        int rightX = f.SpawnX + 1;
        int y = f.SpawnY + 1;
        f.PlacePlayerChest(leftX, y, f.OwnerCharId);
        f.PlacePlayerChest(rightX, y, f.OwnerCharId);

        await f.EnterPlayerAsync(
            OwnerConn,
            f.OwnerCharId,
            "LeftWatcher",
            bag =>
            {
                bag.SetSlot(WoodLogBagSlot, new ItemSlot(f.WoodLog, 11));
                bag.SetSlot(SwordBagSlot, new ItemSlot(f.WoodSword, 1));
            }).ConfigureAwait(true);
        await f.EnterPlayerAsync(GuestConn, f.GuestCharId, "RightWatcher", _ => { }).ConfigureAwait(true);
        f.World.TryUpdateBuildPermission(OwnerConn, "RightWatcher", allow: true).Should().Be(OpStatus.Ok);

        (await f.PutAsync(OwnerConn, leftX, y, 2, WoodLogBagSlot, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.PutAsync(OwnerConn, leftX, y, 30, SwordBagSlot, 0, (ushort)f.WoodSword).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.OpenAsync(OwnerConn, leftX, y, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.OpenAsync(GuestConn, rightX, y, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        f.Sink.Spawns.Clear();
        f.Sink.ChestStatuses.Clear();

        // Uninstall/break the right half directly; zero periodic ticks needed for loot spill.
        f.World.TryUninstallStructure(OwnerConn, rightX, y).Status.Should().Be(OpStatus.Ok);

        f.Chest(rightX, y).Should().BeNull("broken half is cleared immediately");
        f.Chest(leftX, y)!.GetSlot(2).Quantity.Should().Be(11, "surviving half keeps its own stored items");

        // Flush outbound chest packets & AOI entity spawns in 1 tick (well short of SweepIntervalTicks = 30).
        f.Step(1);
        f.Sink.ChestStatuses.Should().Contain(x => x.ConnectionId == GuestConn && x.Status.Status == OpStatus.NotFound,
            "viewer on broken half closes immediately");
        f.Sink.ChestStatuses.Should().Contain(x =>
            x.ConnectionId == OwnerConn &&
            x.Status.Status == OpStatus.Ok &&
            x.Status.Capacity == 27 &&
            x.Status.Secondary == null &&
            x.Status.Primary != null &&
            x.Status.Primary.GetSlot(2).Quantity == 11,
            "viewer on surviving half shrinks live to 27 slots");

        List<EntitySpawnSnapshot> drops = [.. f.Sink.Spawns
            .Where(s => s.ConnectionId == OwnerConn && s.Snapshot.Kind == EntityKind.LootDrop)
            .Select(s => s.Snapshot)];
        drops.Should().Contain(d => d.ArchetypeId == f.WoodSword && d.LootCount == 1, "items from the broken half drop on the ground");
        drops.Should().NotContain(d => d.ArchetypeId == f.WoodLog, "items from the surviving half must not spill");
    }

    [Fact]
    public async Task Chest_DifferentOwners_DoNotMergeIntoDoubleChest()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPlayerAsync(OwnerConn, f.OwnerCharId, "PlayerChestOwner", _ => { }).ConfigureAwait(true);

        int playerChestX = f.ChestX;
        int villageChestX = f.ChestX + 1;
        int y = f.ChestY;
        f.PlacePlayerChest(playerChestX, y, f.OwnerCharId);
        f.PlaceVillageChest(villageChestX, y);

        (await f.OpenAsync(OwnerConn, playerChestX, y, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.Sink.ChestStatuses.Should().ContainSingle(x => x.ConnectionId == OwnerConn && x.Status.Capacity == 27);
    }

    [Fact]
    public async Task HeldGear_PutIntoAndTakenOutOfAChest_StatsAndLookFollowInTheSameTick()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPlayerAsync(OwnerConn, f.OwnerCharId, "Holder", bag => bag.SetSlot(0, f.HaleSword())).ConfigureAwait(true);
        await f.EnterPlayerAsync(GuestConn, f.GuestCharId, "Watcher", _ => { }).ConfigureAwait(true);
        float bare = f.Sink.LatestStats[GuestConn].MaxHealth;
        float armed = f.Sink.LatestStats[OwnerConn].MaxHealth;
        armed.Should().BeGreaterThan(bare, "the enchanted sword gives health from the first tick on");
        (await f.OpenAsync(OwnerConn, f.ChestX, f.ChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        f.Sink.EquipmentChanges.Clear();
        (await f.PutAsync(OwnerConn, f.ChestX, f.ChestY, 0, 0, 0, (ushort)f.WoodSword).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.Sink.LatestStats[OwnerConn].MaxHealth.Should().Be(bare, "the sword is in the chest, so its health is gone");
        f.Sink.EquipmentChanges.Should().ContainSingle().Which.WeaponId.Should().Be(0);

        f.Sink.EquipmentChanges.Clear();
        (await f.TakeAsync(OwnerConn, f.ChestX, f.ChestY, 0, 0, 0, (ushort)f.WoodSword).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.Sink.LatestStats[OwnerConn].MaxHealth.Should().Be(armed);
        f.Sink.EquipmentChanges.Should().ContainSingle().Which.WeaponId.Should().Be((ushort)f.WoodSword);
    }

    [Fact]
    public async Task BagChangeThatLeavesTheGearAlone_SendsNoExtraStatsAndNoLook()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPlayerAsync(
            OwnerConn,
            f.OwnerCharId,
            "Holder",
            bag =>
            {
                bag.SetSlot(0, f.HaleSword());
                bag.SetSlot(12, new ItemSlot(f.WoodLog, 10));
                bag.SetSlot(13, new ItemSlot(f.WoodLog, 3));
            }).ConfigureAwait(true);
        (await f.OpenAsync(OwnerConn, f.ChestX, f.ChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.Step(10);
        f.Sink.StatsSyncs.Clear();
        f.Sink.EquipmentChanges.Clear();

        (await f.PutAsync(OwnerConn, f.ChestX, f.ChestY, 0, 12, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.World.TryDestroyInventoryItem(OwnerConn, 13, 1).Should().Be(OpStatus.Ok);
        f.Step(9);

        f.Sink.StatsSyncs.Should().HaveCount(1, "only the periodic sync falls into these ten ticks");
        f.Sink.EquipmentChanges.Should().BeEmpty();
    }

    [Fact]
    public async Task WeaponCraftedIntoTheHeldSlot_IsShownAndCountedAtOnce()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPlayerAsync(
            OwnerConn,
            f.OwnerCharId,
            "Crafter",
            bag =>
            {
                bag.SetSlot(10, new ItemSlot(f.Economy.Items.ResolveId("wood_plank"), 3));
                bag.SetSlot(11, new ItemSlot(f.Economy.Items.ResolveId("plant_fiber"), 2));
            }).ConfigureAwait(true);
        f.Step(10);
        f.Sink.StatsSyncs.Clear();
        f.Sink.EquipmentChanges.Clear();

        f.World.TryCraftRecipe(OwnerConn, 62, 1).Should().Be(OpStatus.Ok);
        f.Step(1);

        f.FindBagItem(OwnerConn, f.WoodSword).Quantity.Should().Be(1);
        f.Sink.StatsSyncs.Should().NotBeEmpty();
        f.Sink.EquipmentChanges.Should().ContainSingle().Which.WeaponId.Should().Be((ushort)f.WoodSword);
    }

    [Fact]
    public async Task HeldWeaponDroppedAndPickedUpAgain_StatsFollowThePickup()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPlayerAsync(OwnerConn, f.OwnerCharId, "Holder", bag => bag.SetSlot(0, f.HaleSword())).ConfigureAwait(true);
        float armed = f.Sink.LatestStats[OwnerConn].MaxHealth;

        f.World.TryDropInventoryItem(OwnerConn, 0, 1).Should().Be(OpStatus.Ok);
        f.Step(1);
        f.Sink.LatestStats[OwnerConn].MaxHealth.Should().BeLessThan(armed);

        f.Step(30);
        ulong loot = f.Sink.Spawns.Last(s => s.ConnectionId == OwnerConn && s.Snapshot.Kind == EntityKind.LootDrop).Snapshot.NetworkId;
        f.World.EnqueuePickupLoot(OwnerConn, loot).Should().Be(OpStatus.Ok);
        f.Step(2);

        f.FindBagItem(OwnerConn, f.WoodSword).Quantity.Should().Be(1);
        f.Sink.LatestStats[OwnerConn].MaxHealth.Should().Be(armed);
    }

    [Fact]
    public async Task Chest_TakingWithAFullBag_IsRefusedAsAFullBag()
    {
        using Fixture f = await Fixture.CreateAsync(placeChest: false).ConfigureAwait(true);
        await f.EnterPlayerAsync(OwnerConn, f.OwnerCharId, "ChestOwner", bag =>
        {
            for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
            {
                bag.SetSlot(i, new ItemSlot(f.WoodSword, 1, Durability: 10f));
            }
        }).ConfigureAwait(true);
        await f.EnterPlayerAsync(GuestConn, f.GuestCharId, "Visitor", bag => bag.SetSlot(WoodLogBagSlot, new ItemSlot(f.WoodLog, 3)))
            .ConfigureAwait(true);
        f.PlaceVillageChest(f.ChestX, f.ChestY);
        (await f.OpenAsync(GuestConn, f.ChestX, f.ChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.PutAsync(GuestConn, f.ChestX, f.ChestY, 0, WoodLogBagSlot, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.OpenAsync(OwnerConn, f.ChestX, f.ChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        (await f.TakeAsync(OwnerConn, f.ChestX, f.ChestY, 0, ushort.MaxValue, 0, (ushort)f.WoodLog).ConfigureAwait(true))
            .Should().Be(OpStatus.InventoryFull);
    }

    [Fact]
    public async Task Chest_RightTakenBack_ClosesTheWindowAtTheNextPushAndFreesTheChestForTheOwner()
    {
        using Fixture f = await Fixture.CreateAsync(placeChest: false).ConfigureAwait(true);
        await f.EnterPlayerAsync(OwnerConn, f.OwnerCharId, "ChestOwner", bag =>
        {
            bag.SetSlot(WoodLogBagSlot, new ItemSlot(f.WoodLog, 10));
            bag.SetSlot(SwordBagSlot, new ItemSlot(f.WoodLog, 5));
        }).ConfigureAwait(true);
        await f.EnterPlayerAsync(GuestConn, f.GuestCharId, "Visitor", _ => { }).ConfigureAwait(true);
        f.PlacePlayerChest(f.ChestX, f.ChestY, f.OwnerCharId);
        f.World.TryUpdateBuildPermission(OwnerConn, "Visitor", allow: true).Should().Be(OpStatus.Ok);
        (await f.OpenAsync(GuestConn, f.ChestX, f.ChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.World.TryUpdateBuildPermission(OwnerConn, "Visitor", allow: false).Should().Be(OpStatus.Ok);
        f.Sink.ChestStatuses.Clear();

        (await f.PutAsync(OwnerConn, f.ChestX, f.ChestY, 0, WoodLogBagSlot, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        ChestStatusSnapshot told = f.Sink.ChestStatuses.Should().ContainSingle(x => x.ConnectionId == GuestConn).Subject.Status;
        told.Status.Should().Be(OpStatus.Forbidden);
        told.Primary.Should().BeNull("no contents go to somebody who may not have them");

        f.Sink.ChestStatuses.Clear();
        (await f.PutAsync(OwnerConn, f.ChestX, f.ChestY, 0, SwordBagSlot, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.Sink.ChestStatuses.Should().NotContain(x => x.ConnectionId == GuestConn, "the guest watches no more");
    }

    [Fact]
    public async Task Chest_RightTakenBack_TheOwnersCraftingDrawsFromTheChestAtOnce()
    {
        using Fixture f = await Fixture.CreateAsync(placeChest: false).ConfigureAwait(true);
        await f.EnterPlayerAsync(OwnerConn, f.OwnerCharId, "ChestOwner", bag =>
        {
            bag.SetSlot(PlayerInventoryLayout.HotbarCount, new ItemSlot(f.WoodLog, 7));
            bag.SetSlot(PlayerInventoryLayout.HotbarCount + 1, new ItemSlot(f.WoodLog, 3));
        }).ConfigureAwait(true);
        await f.EnterPlayerAsync(GuestConn, f.GuestCharId, "Visitor", _ => { }).ConfigureAwait(true);
        f.PlacePlayerChest(f.ChestX, f.ChestY, f.OwnerCharId);
        (await f.PutAsync(OwnerConn, f.ChestX, f.ChestY, 0, PlayerInventoryLayout.HotbarCount, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.World.TryUpdateBuildPermission(OwnerConn, "Visitor", allow: true).Should().Be(OpStatus.Ok);
        (await f.OpenAsync(GuestConn, f.ChestX, f.ChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.World.TryUpdateBuildPermission(OwnerConn, "Visitor", allow: false).Should().Be(OpStatus.Ok);

        (await f.RunAsync(f.World.Storage.SubmitQuickStackAsync(OwnerConn, 0UL)).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        f.Chest(f.ChestX, f.ChestY)!.GetSlot(0).Quantity.Should().Be(10);
    }

    [Fact]
    public async Task Chest_Transfer_SendsTheBagSlotsFirst_ThenOneCopyToEachViewer_OneOfThemOutOfReach()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterPlayerAsync(OwnerConn, f.OwnerCharId, "ViewerOne", bag => bag.SetSlot(WoodLogBagSlot, new ItemSlot(f.WoodLog, 12)))
            .ConfigureAwait(true);
        await f.EnterPlayerAsync(GuestConn, f.GuestCharId, "ViewerTwo", _ => { }).ConfigureAwait(true);
        (await f.OpenAsync(OwnerConn, f.ChestX, f.ChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        (await f.OpenAsync(GuestConn, f.ChestX, f.ChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.WalkAway(GuestConn, tiles: 40);
        f.Sink.DispatchOrder.Clear();
        f.Sink.ChestStatuses.Clear();

        (await f.PutAsync(OwnerConn, f.ChestX, f.ChestY, 0, WoodLogBagSlot, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        f.Sink.DispatchOrder.Where(static line => line.StartsWith("slot:", StringComparison.Ordinal) || line.StartsWith("chest:", StringComparison.Ordinal))
            .Should().Equal($"slot:{OwnerConn}:{WoodLogBagSlot}", $"chest:{OwnerConn}", $"chest:{GuestConn}");
        f.Sink.ChestStatuses.Should().OnlyContain(static x => x.Status.Status == OpStatus.Ok && x.Status.Primary!.GetSlot(0).Quantity == 12);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Chest_ViewerWhoCannotUseIt_NoLongerHoldsItFromOthersWork(bool dead)
    {
        using Fixture f = await Fixture.CreateAsync(placeChest: false).ConfigureAwait(true);
        await f.EnterPlayerAsync(OwnerConn, f.OwnerCharId, "ChestOwner", bag =>
        {
            bag.SetSlot(PlayerInventoryLayout.HotbarCount, new ItemSlot(f.WoodLog, 7));
            bag.SetSlot(PlayerInventoryLayout.HotbarCount + 1, new ItemSlot(f.WoodLog, 3));
        }).ConfigureAwait(true);
        await f.EnterPlayerAsync(GuestConn, f.GuestCharId, "Visitor", _ => { }).ConfigureAwait(true);
        f.PlacePlayerChest(f.ChestX, f.ChestY, f.OwnerCharId);
        (await f.PutAsync(OwnerConn, f.ChestX, f.ChestY, 0, PlayerInventoryLayout.HotbarCount, 0, (ushort)f.WoodLog).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        f.World.TryUpdateBuildPermission(OwnerConn, "Visitor", allow: true).Should().Be(OpStatus.Ok);
        (await f.OpenAsync(GuestConn, f.ChestX, f.ChestY, open: true).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        if (dead)
        {
            f.Player(GuestConn).IsDead = true;
        }
        else
        {
            f.WalkAway(GuestConn, tiles: 40);
        }

        (await f.RunAsync(f.World.Storage.SubmitQuickStackAsync(OwnerConn, 0UL)).ConfigureAwait(true)).Should().Be(OpStatus.Ok);

        f.Chest(f.ChestX, f.ChestY)!.GetSlot(0).Quantity.Should().Be(10, "a window nobody can use keeps the chest from nobody");
    }

    private sealed class Fixture : IDisposable
    {
        private readonly TestDatabase _database;
        private readonly PersistenceStores _stores;
        private readonly bool _ownsDb;
        private readonly Guid _accountId = Guid.NewGuid();
        private readonly IAccountStore _accounts;
        private bool _accountCreated;

        private Fixture(TestDatabase database, bool ownsDb, PersistenceStores stores, GameEconomy economy)
        {
            _database = database;
            _stores = stores;
            _ownsDb = ownsDb;
            this.Economy = economy;
            _accounts = database.Accounts;
            this.Characters = database.Characters;
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                ChunkDeltaStore = stores.ChunkDeltas,
                CharacterStore = this.Characters,
                WorldRows = new InMemoryWorldRowsStore(characters: this.Characters, chunks: stores.ChunkDeltas),
                Economy = economy,
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
        }

        public RecordingOutboundSink Sink { get; } = new();

        public GameEconomy Economy { get; }

        public ICharacterStore Characters { get; }

        public AuthoritativeWorld World { get; }

        public Guid OwnerCharId { get; } = Guid.Parse("11111111-2222-3333-4444-555555555555");

        public Guid GuestCharId { get; } = Guid.Parse("66666666-7777-8888-9999-aaaaaaaaaaaa");

        public int SpawnX => (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.X / 32f);

        public int SpawnY => (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.Y / 32f);

        public int ChestX => this.SpawnX + 1;

        public int ChestY => this.SpawnY;

        public uint WoodLog => this.Economy.Items.ResolveId("wood_log");

        public uint WoodSword => this.Economy.Items.ResolveId("wood_sword");

        public ItemSlot HaleSword()
        {
            default(ItemEnchantments).TryAppend(new EnchantLine(13, 1), out ItemEnchantments lines).Should().BeTrue();
            return new ItemSlot(this.WoodSword, 1, InstanceId: 909UL, Durability: 70f, Enchantments: lines);
        }

        public static async Task<Fixture> CreateAsync(TestDatabase? database = null, bool placeChest = true)
        {
            bool owns = database is null;
            database ??= TestDatabase.Create(DatabaseProvider.Sqlite);
            PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
            GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
            Fixture fixture = new(database, owns, stores, economy);
            await fixture.World.InitializeFromStoreAsync().ConfigureAwait(true);
            if (placeChest)
            {
                fixture.World.Chunks.Buildings.ForcePlaceStructure(fixture.ChestX, fixture.ChestY, StructureKind.WoodChest);
            }

            return fixture;
        }

        public async Task EnterPlayerAsync(ulong connId, Guid charId, string name, Action<InventoryContainer> seedBag)
        {
            if (!_accountCreated)
            {
                (await _accounts.TryCreateAsync(new AccountRecord(_accountId, "chesttester", "CHESTTESTER", new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false)).ConfigureAwait(true))
                    .Should().BeTrue();
                _accountCreated = true;
            }

            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            seedBag(bag);
            CharacterRecord record = new(
                charId,
                _accountId,
                name,
                1,
                default,
                this.World.DefaultSpawnWorldPosition.X,
                this.World.DefaultSpawnWorldPosition.Y,
                100f,
                100f,
                0,
                InventoryBinaryCodec.Serialize(bag),
                ManualClock.DefaultStart);
            (await this.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
            this.World.TryEnterWorld(connId, record).Status.Should().Be(OpStatus.Ok);
            this.Step(4);
        }

        public PlayerState Player(ulong connId)
        {
            this.World.Players.TryGetByConnection(connId, out PlayerState? player).Should().BeTrue();
            return player!;
        }

        public void WalkAway(ulong connId, int tiles)
        {
            Vector2 away = this.World.DefaultSpawnWorldPosition + new Vector2(tiles * 32f, 0f);
            this.World.Simulation.Entities.SetTransform(this.Player(connId).Entity, new Transform2D(away));
        }

        public void SetChestOwner(int tileX, int tileY, ulong ownerId)
        {
            this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta).Should().BeTrue();
            delta!.Buildings.SetStructureRecord(
                Chunk2D.ToLocalCoord(tileX),
                Chunk2D.ToLocalCoord(tileY),
                new StructureRecord(ownerId, 0, 0, StructureRotation.North, StructureKind.WoodFloor));
            this.World.Chunks.ImportDelta(delta);
        }

        public void PlacePlayerChest(int tileX, int tileY, Guid ownerCharId)
        {
            this.World.Chunks.Buildings.ForcePlaceStructure(tileX, tileY, StructureKind.WoodChest);
            this.SetChestOwner(tileX, tileY, StructureOwners.OwnerIdOf(ownerCharId));
        }

        public void PlaceVillageChest(int tileX, int tileY)
        {
            this.World.Chunks.Buildings.ForcePlaceStructure(tileX, tileY, StructureKind.WoodChest);
            this.SetChestOwner(tileX, tileY, StructureOwners.Village);
        }

        public Task<OpStatus> OpenAsync(ulong connId, int tileX, int tileY, bool open) =>
            this.RunAsync(this.World.Storage.SubmitChestOpenAsync(connId, tileX, tileY, open));

        public Task<OpStatus> PutAsync(ulong connId, int tileX, int tileY, byte chestSlot, ushort bagSlot, ushort quantity, ushort expected) =>
            this.RunAsync(this.World.Storage.SubmitChestTransferAsync(connId, tileX, tileY, chestSlot, take: false, bagSlot, quantity, expected));

        public Task<OpStatus> TakeAsync(ulong connId, int tileX, int tileY, byte chestSlot, ushort bagSlot, ushort quantity, ushort expected) =>
            this.RunAsync(this.World.Storage.SubmitChestTransferAsync(connId, tileX, tileY, chestSlot, take: true, bagSlot, quantity, expected));

        public async Task<OpStatus> RunAsync(ValueTask<WorldMutationOutcome> pending)
        {
            this.World.StepFixedTick();
            return (await pending.ConfigureAwait(true)).Status;
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public ChestState? Chest(int tileX, int tileY)
        {
            if (!this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) || delta is null)
            {
                return null;
            }

            return delta.Contents.TryGetChest(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), out ChestState? chest) ? chest : null;
        }

        public ItemSlot FindBagItem(ulong connId, uint itemId)
        {
            List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
            this.World.TryGetInventorySnapshot(connId, slots).Should().BeTrue();
            return slots.First(s => s.Slot.ItemId == itemId).Slot;
        }

        public void Dispose()
        {
            _stores.Dispose();
            if (_ownsDb)
            {
                _database.Dispose();
            }
        }
    }
}
