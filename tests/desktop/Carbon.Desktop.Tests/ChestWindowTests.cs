// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Networking.Storage;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Enchanting;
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
    public void ChestLayout_HitTest_ResolvesSingle27AndDouble54ChestLayoutsWithin720p()
    {
        const int ViewW = 1280;
        const int ViewH = 720;

        foreach (int capacity in new[] { ChestLayout.SingleChestSlots, ChestLayout.DoubleChestSlots })
        {
            (float ox, float oy) = ChestLayout.Origin(ViewW, ViewH, capacity);
            oy.Should().BeGreaterThanOrEqualTo(0f);
            (oy + ChestLayout.PanelHeight(capacity)).Should().BeLessThanOrEqualTo(ViewH);

            ChestLayout.HitTest(Center(ChestLayout.CloseRect(ox, oy)), ViewW, ViewH, out int closeIdx, capacity).Should().Be(ChestTarget.Close);
            closeIdx.Should().Be(-1);

            for (int i = 0; i < capacity; i++)
            {
                RectangleF rect = ChestLayout.ChestSlotRect(ox, oy, i, capacity);
                ChestLayout.HitTest(Center(rect), ViewW, ViewH, out int hitIndex, capacity).Should().Be(ChestTarget.ChestSlot);
                hitIndex.Should().Be(i);
            }

            for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
            {
                RectangleF rect = ChestLayout.BagRect(ox, oy, i, capacity);
                ChestLayout.HitTest(Center(rect), ViewW, ViewH, out int hitIndex, capacity).Should().Be(ChestTarget.BagSlot);
                hitIndex.Should().Be(i);
            }

            Vector2 outside = new(ox - 10f, oy - 10f);
            ChestLayout.Contains(outside, ViewW, ViewH, capacity).Should().BeFalse();
            ChestLayout.HitTest(outside, ViewW, ViewH, out int noneIdx, capacity).Should().Be(ChestTarget.None);
            noneIdx.Should().Be(-1);
        }
    }

    [Fact]
    public void ChestSession_OnStatus_UpdatesActive_IgnoresStaleAndClosesOnNotFound()
    {
        ChestSession session = new(static () => null);

        // Unrequested status packet is ignored.
        using ChestStatus unrequested = MakeStatus(OpStatus.Ok, 10, 20, slotIndex: 2, itemId: 15, quantity: 7, capacity: 27);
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
        using ChestStatus paired = MakeStatus(OpStatus.Ok, 10, 20, slotIndex: 53, itemId: 22, quantity: 3, capacity: 54);
        session.OnStatus(paired);
        session.Active.Capacity.Should().Be(54);
        session.Active.IsDouble.Should().BeTrue();
        session.Active.Slots.Length.Should().Be(54);
        session.Active.Slots[53].ItemId.Should().Be(22);

        // Status packet for a different chest tile is ignored while viewing (10, 20).
        using ChestStatus otherChest = MakeStatus(OpStatus.Ok, 99, 99, slotIndex: 0, itemId: 40, quantity: 1, capacity: 27);
        session.OnStatus(otherChest);
        session.Active.TileX.Should().Be(10);
        session.Active.Slots[0].IsEmpty.Should().BeTrue();

        // OpStatus.NotFound closes the active chest and clears the pending request.
        using ChestStatus gone = new() { Status = OpStatus.NotFound, TileX = 10, TileY = 20, Capacity = 27 };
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

            InteractionController interaction = new(session);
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

    private static Vector2 Center(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    private static ChestStatus MakeStatus(OpStatus status, int x, int y, byte slotIndex, ushort itemId, int quantity, byte capacity) => new()
    {
        Status = status,
        TileX = x,
        TileY = y,
        Capacity = capacity,
        SlotIndices = [slotIndex],
        ItemIds = [itemId],
        Quantities = [quantity],
        Durabilities = [45f],
        UpgradeLevels = [4],
        FreshnessSeconds = [0f],
        EnchantLines = [0x0201UL],
        EnchantCounts = [1],
    };
}
