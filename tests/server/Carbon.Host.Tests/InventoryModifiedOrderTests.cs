// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Application.World.Inventory;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Characterization of the order of the changed-slot list each slot command reports: the clients apply it as a diff,
/// so the order is wire-visible and a refactor must keep it.
/// </summary>
public sealed class InventoryModifiedOrderTests
{
    [Fact]
    public void Execute_MoveDownwards_ReportsBothSlotsInAscendingIndexOrder()
    {
        InventoryServiceTests.Harness h = new();
        h.Player.Inventory.SetSlot(14, new ItemSlot(StarterGameCatalog.WoodLog, 5));
        h.Player.Inventory.SetSlot(3, new ItemSlot(TestItemIds.StoneChunk, 2));

        Run(h, new InventorySlotCommand(InventorySlotCommandKind.Move, 14, 3), out List<(ushort SlotIndex, ItemSlot Slot)> modified).Should().Be(OpStatus.Ok);

        Indexes(modified).Should().Equal([3, 14]);
        modified[0].Slot.ItemId.Should().Be(StarterGameCatalog.WoodLog);
    }

    [Fact]
    public void Execute_SplitUpwards_ReportsSourceThenTarget()
    {
        InventoryServiceTests.Harness h = new();
        h.Player.Inventory.SetSlot(20, new ItemSlot(StarterGameCatalog.WoodLog, 10));

        Run(h, new InventorySlotCommand(InventorySlotCommandKind.Split, 20, 4, 3), out List<(ushort SlotIndex, ItemSlot Slot)> modified).Should().Be(OpStatus.Ok);

        Indexes(modified).Should().Equal([20, 4]);
        modified[0].Slot.Quantity.Should().Be(7);
        modified[1].Slot.Quantity.Should().Be(3);
    }

    [Fact]
    public void Execute_Sort_ReportsChangedSlotsInAscendingIndexOrder()
    {
        InventoryServiceTests.Harness h = new();
        h.Player.Inventory.SetSlot(30, new ItemSlot(StarterGameCatalog.WoodLog, 4));
        h.Player.Inventory.SetSlot(12, new ItemSlot(StarterGameCatalog.WoodLog, 4));
        h.Player.Inventory.SetSlot(20, new ItemSlot(TestItemIds.StoneChunk, 1));

        Run(h, new InventorySlotCommand(InventorySlotCommandKind.Sort, 0), out List<(ushort SlotIndex, ItemSlot Slot)> modified).Should().Be(OpStatus.Ok);

        List<int> indexes = Indexes(modified);
        indexes.Should().NotBeEmpty();
        indexes.Should().BeInAscendingOrder();
        indexes.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Execute_Destroy_ReportsTheOneSlotWithTheRemainder()
    {
        InventoryServiceTests.Harness h = new();
        h.Player.Inventory.SetSlot(11, new ItemSlot(StarterGameCatalog.WoodLog, 9));

        Run(h, new InventorySlotCommand(InventorySlotCommandKind.Destroy, 11, Quantity: 4), out List<(ushort SlotIndex, ItemSlot Slot)> modified).Should().Be(OpStatus.Ok);

        modified.Should().Equal([(11, new ItemSlot(StarterGameCatalog.WoodLog, 5))]);
    }

    [Fact]
    public void Execute_Drop_ReportsTheOneSlotWithTheRemainder()
    {
        InventoryServiceTests.Harness h = new();
        h.Player.Inventory.SetSlot(9, new ItemSlot(StarterGameCatalog.WoodLog, 9));

        Run(h, new InventorySlotCommand(InventorySlotCommandKind.Drop, 9, Quantity: 9), out List<(ushort SlotIndex, ItemSlot Slot)> modified).Should().Be(OpStatus.Ok);

        modified.Should().Equal([(9, ItemSlot.Empty)]);
    }

    private static OpStatus Run(InventoryServiceTests.Harness h, in InventorySlotCommand command, out List<(ushort SlotIndex, ItemSlot Slot)> modified)
    {
        modified = [];
        return h.Inventory.Execute(h.Player, in command, Vector2.Zero, modified);
    }

    private static List<int> Indexes(List<(ushort SlotIndex, ItemSlot Slot)> modified) => [.. modified.Select(static m => (int)m.SlotIndex)];
}
