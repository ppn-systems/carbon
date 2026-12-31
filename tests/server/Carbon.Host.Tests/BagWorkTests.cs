// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy.Enhancement;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Maps.Building;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class BagWorkTests
{
    private const float TileSize = 32f;
    private const uint StackableItemId = 4U;

    [Fact]
    public void Move_TwoBagSlots_SwapsThemAndReportsBoth()
    {
        Harness h = new();
        h.Player.Inventory.SetSlot(0, new ItemSlot(StackableItemId, 3));
        List<(ushort SlotIndex, ItemSlot Slot)> modified = [];

        InventorySlotRules.Move(h.Rules, h.Player.Inventory, 0, 5, modified).Should().Be(OpStatus.Ok);

        h.Player.Inventory.GetSlot(5).Should().Be(new ItemSlot(StackableItemId, 3));
        h.Player.Inventory.GetSlot(0).IsEmpty.Should().BeTrue();
        modified.Should().HaveCount(2);
    }

    [Fact]
    public void Move_SlotOutsideTheInventory_IsInvalid()
    {
        Harness h = new();

        InventorySlotRules.Move(h.Rules, h.Player.Inventory, 0, ushort.MaxValue, []).Should().Be(OpStatus.Invalid);
    }

    [Fact]
    public void Drop_PartOfAStack_KeepsTheRestAndSpawnsTheDroppedPartAsLoot()
    {
        Harness h = new();
        h.Player.Inventory.SetSlot(2, new ItemSlot(StackableItemId, 5));
        List<(ushort SlotIndex, ItemSlot Slot)> modified = [];

        h.Bag.Drop.DropLocked(h.Player, 2, 2, new Vector2(100f, 100f), modified).Should().Be(OpStatus.Ok);

        h.Player.Inventory.GetSlot(2).Quantity.Should().Be(3);
        modified.Should().Equal((2, new ItemSlot(StackableItemId, 3)));
        h.Book.Count.Should().Be(1);
        h.Book.TryGet(h.LastLootNetworkId, out GroundDrop dropped).Should().BeTrue();
        dropped.Item.Quantity.Should().Be(2);
        dropped.DroppedBy.Should().Be(h.Player.Session.CharacterId, "the dropper's own auto-collect must ignore it");
    }

    [Fact]
    public void Drop_WithShippedEconomy_ReservesTheStackForTheDropperLikeKillLoot()
    {
        Harness h = new() { Economy = Carbon.Economy.GameEconomy.LoadFromDirectory(Carbon.Economy.GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!) };
        h.Player.Inventory.SetSlot(2, new ItemSlot(StackableItemId, 5));

        h.Bag.Drop.DropLocked(h.Player, 2, 0, new Vector2(100f, 100f), []).Should().Be(OpStatus.Ok);

        h.Book.TryGet(h.LastLootNetworkId, out GroundDrop dropped).Should().BeTrue();
        dropped.CanBePickedUpBy(Guid.NewGuid(), 100UL + (59UL * 30UL)).Should().BeFalse("another player waits out the drop protection");
        dropped.CanBePickedUpBy(Guid.NewGuid(), 100UL + (60UL * 30UL)).Should().BeTrue("after groundLoot.ownerProtectionSeconds (60 s) anyone may take it");
        dropped.CanBePickedUpBy(h.Player.Session.CharacterId, 100UL).Should().BeTrue("the dropper can always take it back by hand");
    }

    [Fact]
    public void Drop_NoEconomyLoaded_LivesTheDefaultGroundLootLifetimeAtTheTickRate()
    {
        Harness h = new();
        h.Player.Inventory.SetSlot(2, new ItemSlot(StackableItemId, 5));

        h.Bag.Drop.DropLocked(h.Player, 2, 0, new Vector2(100f, 100f), []).Should().Be(OpStatus.Ok);

        h.Book.TryGet(h.LastLootNetworkId, out GroundDrop dropped).Should().BeTrue();
        dropped.LifetimeTicks.Should().Be(180UL * 30UL, "the GroundLootConfig default (180 s) at 30 Hz, not a hard-coded 120 s (audit MAGIC-1)");
    }

    [Fact]
    public void Drop_EmptySlot_IsNotFound()
    {
        Harness h = new();

        h.Bag.Drop.DropLocked(h.Player, 1, 0, Vector2.Zero, []).Should().Be(OpStatus.NotFound);
        h.Book.Count.Should().Be(0);
    }

    [Fact]
    public void TryPickup_LootInReach_MovesItIntoTheBagAndReplicatesTheSlot()
    {
        Harness h = new();
        h.GroundLoot.Spawn(new Vector2(10f, 0f), new ItemSlot(StackableItemId, 4));

        h.Pickup.TryPickup(h.Player, h.LastLootNetworkId, 36f).Should().BeTrue();

        h.Player.Inventory.CountItem(StackableItemId).Should().Be(4);
        h.Outbound.Pending.SlotChanges.Should().NotBeEmpty();
        h.DirtyMarks.Should().Be(1);
    }

    [Fact]
    public void TryPickup_LootOutOfReach_TakesNothing()
    {
        Harness h = new();
        h.GroundLoot.Spawn(new Vector2(500f, 0f), new ItemSlot(StackableItemId, 4));

        h.Pickup.TryPickup(h.Player, h.LastLootNetworkId, 36f).Should().BeFalse();

        h.Player.Inventory.CountItem(StackableItemId).Should().Be(0);
        h.DirtyMarks.Should().Be(0);
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void IsNearForgeStation_AnvilTilesAway_IsInReachUpToFiveTiles(int tilesAway, bool expected)
    {
        Harness h = new();
        h.Buildings.ForcePlaceStructure(tilesAway, 0, StructureKind.ForgeAnvil);

        h.Bag.Venues.IsNearForgeStation(new Vector2(0.5f * TileSize, 0.5f * TileSize)).Should().Be(expected);
    }

    [Theory]
    [InlineData(StructureKind.Workbench, CraftingStation.Workbench, 5, true)]
    [InlineData(StructureKind.Workbench, CraftingStation.Workbench, 6, false)]
    [InlineData(StructureKind.Campfire, CraftingStation.Stove, 5, true)]
    [InlineData(StructureKind.Campfire, CraftingStation.Stove, 6, false)]
    public void IsCraftingStationAvailable_StationTilesAway_IsInReachUpToFiveTiles(StructureKind built, CraftingStation station, int tilesAway, bool expected)
    {
        Harness h = new();
        h.Buildings.ForcePlaceStructure(0, -tilesAway, built);

        h.Bag.Venues.IsCraftingStationAvailable(station, new Vector2(0.5f * TileSize, 0.5f * TileSize)).Should().Be(expected);
    }

    [Theory]
    [InlineData(31f, 112UL, true)]
    [InlineData(33f, 112UL, false)]
    [InlineData(31f, 111UL, false)]
    public void CollectNearbyGroundLoot_StackAtDistance_IsCollectedWithin32PxAfterTheGrace(float distance, ulong now, bool expected)
    {
        Harness h = new();
        h.GroundLoot.Spawn(new Vector2(distance, 0f), new ItemSlot(StackableItemId, 4));
        h.Tick = now;

        h.Pickup.CollectNearbyGroundLoot(h.Player, Vector2.Zero);

        h.Player.Inventory.CountItem(StackableItemId).Should().Be(expected ? 4 : 0);
    }

    [Fact]
    public void Upgrade_AwayFromAnyForge_IsOutOfRange()
    {
        Harness h = new();

        ForgeSeriesReport report = new();

        h.Bag.Enhance.UpgradeLocked(h.Player, new ForgeSeriesOrder(0, 0, 1), Vector2.Zero, report)
            .Should().Be(OpStatus.OutOfRange);
        report.Attempts.Should().Be(0);
        report.Experience.Should().Be(0U);
    }

    [Fact]
    public void IsNearForgeStation_IntactAnvilWithinFiveTiles_IsTrue()
    {
        Harness h = new();
        h.Buildings.ForcePlaceStructure(4, 0, StructureKind.ForgeAnvil);

        h.Bag.Venues.IsNearForgeStation(new Vector2(0.5f * TileSize, 0.5f * TileSize)).Should().BeTrue();
        h.Bag.Venues.IsNearForgeStation(new Vector2(20f * TileSize, 0f)).Should().BeFalse();
    }

    [Fact]
    public void Craft_StationRecipeAwayFromItsStation_IsOutOfRange()
    {
        Harness h = new();
        CraftingRecipe? stationRecipe = null;
        foreach (CraftingRecipe recipe in h.Rules.Recipes.All)
        {
            if (recipe.Station == CraftingStation.Workbench)
            {
                stationRecipe = recipe;
                break;
            }
        }

        stationRecipe.Should().NotBeNull("the shipped recipes include workbench recipes");
        h.Bag.Craft.CraftLocked(h.Player, stationRecipe!, 1, Vector2.Zero, out int crafted).Should().Be(OpStatus.OutOfRange);
        crafted.Should().Be(0);
    }

    internal sealed class Harness
    {
        private readonly WorldTables _tables = TestTables.Of(ItemRules.LoadShippedDefaults());
        private readonly NetworkIds _ids = new(7000UL);

        public Harness()
        {
            GroundLootRig loot = new(this.Simulation, _tables, _ids, this.Clock);
            this.GroundLoot = loot.Drops;
            this.Book = loot.Book;
            this.Bag = new BagRig(this.World, _tables, this.Clock, this.GroundLoot);
            this.Pickup = new GroundLootPickupService(
                this.Simulation,
                loot.Book,
                loot.Walkover,
                this.Clock,
                OpenGround.World().Hand,
                new BagPickup(_tables, loot.Book, new BagReplicator(this.Outbound), new RecordingCharacterChanges(_ => this.DirtyMarks++), static _ => false, static (_, _) => { }),
                new WalletPickup(loot.Book, new BagReplicator(this.Outbound), this.Clock, new RecordingCharacterChanges(_ => this.DirtyMarks++), LonePartyGold.Create(this.Simulation, new RecordingCharacterChanges(), new BagReplicator(this.Outbound), this.Clock)));

            ConnectedPlayerSession session = new(9UL, Guid.NewGuid(), Guid.NewGuid(), "Tester", 900UL, 0, 0);
            CharacterRecord character = new(
                session.CharacterId, session.AccountId, "Tester", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);
            this.Player = new PlayerState(
                session,
                this.Simulation.SpawnNetworkEntity(session.PlayerNetworkId, Vector2.Zero, 7f),
                character,
                new InventoryContainer(PlayerInventoryLayout.TotalCapacity));
        }

        public WorldTickClock Clock { get; } = TestClock.At(100UL);

        public ulong Tick
        {
            get => this.Clock.CurrentTick;
            set => this.Clock.WindTo(value);
        }

        public ItemRules Rules => _tables.ItemRules;

        public Carbon.Economy.GameEconomy? Economy
        {
            get;
            init
            {
                field = value;
                _tables.SwapEconomy(value);
            }
        }

        public WorldSimulation Simulation { get; } = new();

        public ChunkWorld2D World { get; } = OpenGround.World();

        public BuildingGrid Buildings => this.World.Buildings;

        public OutboundTickBuffer Outbound { get; } = new();

        public GroundLootService GroundLoot { get; }

        public GroundLootBook Book { get; }

        public BagRig Bag { get; }

        public GroundLootPickupService Pickup { get; }

        public PlayerState Player { get; }

        public ulong LastLootNetworkId => _ids.Last;

        public int DirtyMarks { get; private set; }
    }
}
