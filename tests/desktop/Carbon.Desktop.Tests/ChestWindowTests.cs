// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Items.Storage.S2C;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Economy.Storage;
using Carbon.Desktop.Networking.Economy;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Client storage chest layout, session state machine, and interaction targeting tests (ADR-072).</summary>
public sealed class ChestWindowTests
{
    private static readonly StructureCatalog s_structures = StructureCatalog.LoadEmbedded();

    [Fact]
    public void ChestLayout_HitTest_ResolvesEveryControlOfBothChestsWithin720p()
    {
        const int ViewW = 1280;
        const int ViewH = 720;

        foreach (int capacity in new[] { ChestLayout.SingleChestSlots, ChestLayout.DoubleChestSlots })
        {
            ChestLayout layout = ChestLayout.For(ViewW, ViewH, capacity);
            layout.Window.Y.Should().BeGreaterThanOrEqualTo(0f);
            layout.Window.Bottom.Should().BeLessThanOrEqualTo(ViewH);
            layout.Window.Width.Should().Be(484f);
            layout.Window.Height.Should().Be(capacity == ChestLayout.SingleChestSlots ? 500f : 644f);
            layout.ChestCard.Bottom.Should().BeLessThan(layout.BagRect(9).Y, "the chest stands above the bag");
            layout.BagRect(0).Y.Should().BeGreaterThan(layout.BagRect(35).Y, "the hotbar row is the last one");

            layout.HitTest(Center(layout.Close), out int closeIdx).Should().Be(ChestTarget.Close);
            layout.HitTest(Center(layout.TakeAll), out _).Should().Be(ChestTarget.TakeAll);
            layout.HitTest(Center(layout.StoreMatching), out _).Should().Be(ChestTarget.StoreMatching);
            closeIdx.Should().Be(-1);

            for (int i = 0; i < capacity; i++)
            {
                RectangleF rect = layout.SlotRect(i);
                rect.Width.Should().Be(44f, "both chests keep Medium cells");
                layout.HitTest(Center(rect), out int hitIndex).Should().Be(ChestTarget.ChestSlot);
                hitIndex.Should().Be(i);
            }

            for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
            {
                RectangleF rect = layout.BagRect(i);
                layout.HitTest(Center(rect), out int hitIndex).Should().Be(ChestTarget.BagSlot);
                hitIndex.Should().Be(i);
            }

            Vector2 outside = new(layout.Window.X - 10f, layout.Window.Y - 10f);
            layout.Window.Contains(outside).Should().BeFalse();
            layout.HitTest(outside, out int noneIdx).Should().Be(ChestTarget.None);
            noneIdx.Should().Be(-1);
        }
    }

    [Fact]
    public void ChestSession_OnStatus_UpdatesActive_IgnoresStaleAndClosesOnNotFound()
    {
        ChestSession session = new(Outbox.Offline, static (_, _, _) => { });

        // Unrequested status packet is ignored.
        using ChestChangedEvent unrequested = MakeStatus(OpStatus.Ok, 10, 20, slotIndex: 2, itemId: 15, quantity: 7, capacity: 27);
        session.OnStatus(unrequested);
        session.Active.Should().BeNull();

        // After tracking an open request for (10, 20), matching status populates Active.
        session.ExpectTileResponse(10, 20);
        session.OnStatus(unrequested);
        session.Active.Should().NotBeNull();
        session.Active!.TileX.Should().Be(10);
        session.Active.TileY.Should().Be(20);
        session.Active.Slots.Length.Should().Be(27);
        session.Active.IsDouble.Should().BeFalse();
        session.Active.Slots[2].ItemId.Should().Be(15);
        session.Active.Slots[2].Quantity.Should().Be(7);
        session.Active.Slots[2].Enchantments.Should().Be(new ItemEnchantments(0x0201UL, 1));

        // Paired 54-slot status packet expands Active to 54 slots cleanly.
        using ChestChangedEvent paired = MakeStatus(OpStatus.Ok, 10, 20, slotIndex: 53, itemId: 22, quantity: 3, capacity: 54);
        session.OnStatus(paired);
        session.Active.Capacity.Should().Be(54);
        session.Active.IsDouble.Should().BeTrue();
        session.Active.Slots.Length.Should().Be(54);
        session.Active.Slots[53].ItemId.Should().Be(22);

        // Status packet for a different chest tile is ignored while viewing (10, 20).
        using ChestChangedEvent otherChest = MakeStatus(OpStatus.Ok, 99, 99, slotIndex: 0, itemId: 40, quantity: 1, capacity: 27);
        session.OnStatus(otherChest);
        session.Active.TileX.Should().Be(10);
        session.Active.Slots[0].IsEmpty.Should().BeTrue();

        // OpStatus.NotFound closes the active chest and clears the pending request.
        using ChestChangedEvent gone = new() { Status = OpStatus.NotFound, TileX = 10, TileY = 20, Capacity = 27 };
        session.OnStatus(gone);
        session.Active.Should().BeNull();
        session.OnStatus(unrequested);
        session.Active.Should().BeNull("late packet after NotFound must stay ignored");

        // Close clears Active and ignores subsequent packets until requested again.
        session.ExpectTileResponse(10, 20);
        session.OnStatus(unrequested);
        session.Active.Should().NotBeNull();
        session.Close();
        session.Active.Should().BeNull();
        session.OnStatus(unrequested);
        session.Active.Should().BeNull();
    }

    [Fact]
    public async Task InteractionController_Refresh_TargetsPlacedWoodChest()
    {
        RecordingWorldSession session = new() { World = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)) };
        try
        {
            float tileSize = session.ChunkWorld.TileSize;
            s_structures.TryGet(StructureKind.WoodChest, out StructureDefinition def).Should().BeTrue();
            StructureTile chestTile = def.CreateTile();
            session.ChunkWorld.Buildings.PlaceStructure(12, 8, in chestTile);
            session.PlayerPosition = new Vector2(12.5f * tileSize, 9.0f * tileSize);

            InteractionController interaction = Interactions.Controller(session);
            InteractionTarget target = interaction.Refresh();

            target.Exists.Should().BeTrue();
            target.Kind.Should().Be(InteractionKind.Chest);
            target.TileX.Should().Be(12);
            target.TileY.Should().Be(8);
        }
        finally
        {
            await session.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task InteractionController_Refresh_BlocksIndoorChestFromOutsideHouse_AndAllowsInDoorwayOrInside()
    {
        RecordingWorldSession session = new() { World = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)) };
        try
        {
            float tile = session.ChunkWorld.TileSize;
            BuildingGrid buildings = session.ChunkWorld.Buildings;
            s_structures.TryGet(StructureKind.WoodWall, out StructureDefinition wallDef).Should().BeTrue();
            s_structures.TryGet(StructureKind.WoodDoor, out StructureDefinition doorDef).Should().BeTrue();
            s_structures.TryGet(StructureKind.WoodChest, out StructureDefinition chestDef).Should().BeTrue();
            StructureTile wall = wallDef.CreateTile();
            StructureTile door = doorDef.CreateTile();
            StructureTile chest = chestDef.CreateTile();

            for (int x = 10; x <= 14; x++)
            {
                buildings.PlaceStructure(x, 10, in wall);
                buildings.PlaceStructure(x, 14, in wall);
            }

            for (int y = 11; y <= 13; y++)
            {
                buildings.PlaceStructure(10, y, in wall);
                buildings.PlaceStructure(14, y, in wall);
            }

            buildings.PlaceStructure(12, 14, in door);
            buildings.PlaceStructure(12, 12, in chest);

            InteractionController interaction = Interactions.Controller(session);

            // Behind west wall outside the house: chest is unreachable.
            session.PlayerPosition = new Vector2(9.5f * tile, 12.5f * tile);
            interaction.Refresh().Exists.Should().BeFalse();

            // Outside front door (closed): door can be toggled, chest cannot be targeted.
            session.PlayerPosition = new Vector2(12.5f * tile, 15.5f * tile);
            InteractionTarget closedDoorOutside = interaction.Refresh();
            closedDoorOutside.Kind.Should().Be(InteractionKind.OpenDoor);

            // Even when the front door is open, standing outside the house still blocks targeting the chest inside.
            buildings.SetDoorState(12, 14, DoorState.Open, out _).Should().BeTrue();
            InteractionTarget openDoorOutside = interaction.Refresh();
            openDoorOutside.Kind.Should().Be(InteractionKind.CloseDoor);

            // Outside beside the south wall (beyond door prompt? No, chest is 3.5 tiles away -> still blocked).
            session.PlayerPosition = new Vector2(11.5f * tile, 15.5f * tile);
            interaction.Refresh().Kind.Should().NotBe(InteractionKind.Chest);

            // Inside the room: chest is targeted.
            session.PlayerPosition = new Vector2(12.5f * tile, 13.0f * tile);
            InteractionTarget inside = interaction.Refresh();
            inside.Kind.Should().Be(InteractionKind.Chest);
            inside.TileX.Should().Be(12);
            inside.TileY.Should().Be(12);
        }
        finally
        {
            await session.DisposeAsync().ConfigureAwait(true);
        }
    }

    private static Vector2 Center(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    private static ChestChangedEvent MakeStatus(OpStatus status, int x, int y, byte slotIndex, ushort itemId, int quantity, byte capacity) => new()
    {
        Status = status,
        TileX = x,
        TileY = y,
        Capacity = capacity,
        Slots =
        [
            new ItemSlotWire
            {
                SlotIndex = slotIndex,
                Stack = new ItemStackWire { ItemId = itemId, Quantity = quantity, Durability = 45f, UpgradeLevel = 4, EnchantLines = 0x0201UL, EnchantCount = 1 },
            },
        ],
    };
}
