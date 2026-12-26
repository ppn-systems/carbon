// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

public sealed class InventorySlotRulesTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    [Fact]
    public void Move_SwapTwoBagSlots_ReportsBothInIndexOrder()
    {
        InventoryContainer bag = NewBag();
        bag.SetSlot(14, new ItemSlot(StarterGameCatalog.WoodLog, 5));
        bag.SetSlot(3, new ItemSlot(TestItemIds.StoneChunk, 2));
        List<(ushort SlotIndex, ItemSlot Slot)> modified = [];

        InventorySlotRules.Move(s_rules, bag, 14, 3, modified).Should().Be(OpStatus.Ok);

        modified.Should().Equal([(3, new ItemSlot(StarterGameCatalog.WoodLog, 5)), (14, new ItemSlot(TestItemIds.StoneChunk, 2))]);
    }

    [Fact]
    public void Move_OutOfRangeSlot_IsInvalidAndChangesNothing()
    {
        InventoryContainer bag = NewBag();
        List<(ushort SlotIndex, ItemSlot Slot)> modified = [];

        InventorySlotRules.Move(s_rules, bag, 0, ushort.MaxValue, modified).Should().Be(OpStatus.Invalid);
        modified.Should().BeEmpty();
    }

    [Fact]
    public void Split_PartOfAStack_ReportsSourceThenTarget()
    {
        InventoryContainer bag = NewBag();
        bag.SetSlot(20, new ItemSlot(StarterGameCatalog.WoodLog, 10));
        List<(ushort SlotIndex, ItemSlot Slot)> modified = [];

        InventorySlotRules.Split(s_rules, bag, 20, 4, 3, modified).Should().Be(OpStatus.Ok);

        modified.Should().Equal([(20, new ItemSlot(StarterGameCatalog.WoodLog, 7)), (4, new ItemSlot(StarterGameCatalog.WoodLog, 3))]);
    }

    [Fact]
    public void Split_EmptySource_IsNotFound() =>
        InventorySlotRules.Split(s_rules, NewBag(), 20, 4, 3, []).Should().Be(OpStatus.NotFound);

    [Fact]
    public void Sort_ScatteredStacks_MergesThemAndASecondSortReportsNothing()
    {
        InventoryContainer bag = NewBag();
        bag.SetSlot(30, new ItemSlot(StarterGameCatalog.WoodLog, 4));
        bag.SetSlot(12, new ItemSlot(StarterGameCatalog.WoodLog, 4));
        List<(ushort SlotIndex, ItemSlot Slot)> modified = [];

        InventorySlotRules.Sort(s_rules, bag, modified).Should().Be(OpStatus.Ok);
        modified.Should().NotBeEmpty();
        bag.CountItem(StarterGameCatalog.WoodLog).Should().Be(8, "sorting conserves quantity");

        InventorySlotRules.Sort(s_rules, bag, modified).Should().Be(OpStatus.Ok);
        modified.Should().BeEmpty("a sorted backpack does not change");
    }

    [Theory]
    [InlineData(4, 5)]
    [InlineData(0, 0)]
    [InlineData(50, 0)]
    public void Destroy_Quantity_LeavesTheRemainder(int quantity, int remaining)
    {
        InventoryContainer bag = NewBag();
        bag.SetSlot(11, new ItemSlot(StarterGameCatalog.WoodLog, 9));
        List<(ushort SlotIndex, ItemSlot Slot)> modified = [];

        InventorySlotRules.Destroy(bag, 11, quantity, modified).Should().Be(OpStatus.Ok);

        bag.GetSlot(11).Quantity.Should().Be(remaining);
        modified.Should().ContainSingle().Which.SlotIndex.Should().Be(11);
    }

    [Fact]
    public void TouchesGear_HeldSlotOrEquipment_IsTrue()
    {
        InventorySlotRules.TouchesGear([(5, ItemSlot.Empty)], selectedHotbarSlot: 2).Should().BeFalse();
        InventorySlotRules.TouchesGear([(2, ItemSlot.Empty)], selectedHotbarSlot: 2).Should().BeTrue("the held slot changes stats");
        InventorySlotRules.TouchesGear([(PlayerInventoryLayout.BagLimit, ItemSlot.Empty)], selectedHotbarSlot: 2).Should().BeTrue("equipment changes stats");
    }

    [Theory]
    [InlineData(11, StarterGameCatalog.WoodLog, true)]
    [InlineData(11, TestItemIds.StoneChunk, false)]
    [InlineData(11, 0, true)]
    [InlineData(12, TestItemIds.StoneChunk, true)]
    [InlineData(ushort.MaxValue, TestItemIds.StoneChunk, true)]
    public void StillHolds_TheItemTheClientSaw_IsFalseOnlyForAnotherItemInTheSlot(int slot, int expected, bool holds)
    {
        InventoryContainer bag = NewBag();
        bag.SetSlot(11, new ItemSlot(StarterGameCatalog.WoodLog, 9));

        InventorySlotRules.StillHolds(bag, (ushort)slot, (ushort)expected).Should().Be(holds);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(PlayerInventoryLayout.BagLimit - 1, false)]
    [InlineData(PlayerInventoryLayout.BagLimit, true)]
    public void IsHeldOrWorn_TheHeldSlotOrEquipment_IsTrue(int slot, bool heldOrWorn) =>
        InventorySlotRules.IsHeldOrWorn((ushort)slot, selectedHotbarSlot: 2).Should().Be(heldOrWorn);

    private static InventoryContainer NewBag() => new(PlayerInventoryLayout.TotalCapacity);
}
