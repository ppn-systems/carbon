// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A right click or Shift+click on an accessory equips it, in the free slot first.</summary>
public sealed class QuickEquipTests
{
    private const ushort BagSlot = 12;
    private readonly SyncedItemCatalog _items = new();
    private readonly InventoryContainer _inventory = new(PlayerInventoryLayout.TotalCapacity);

    [Theory]
    [InlineData(false, false, PlayerInventoryLayout.Accessory1Slot)]
    [InlineData(true, false, PlayerInventoryLayout.Accessory2Slot)]
    [InlineData(false, true, PlayerInventoryLayout.Accessory1Slot)]
    [InlineData(true, true, PlayerInventoryLayout.Accessory1Slot)]
    public void Resolve_AnAccessoryInTheBag_TakesTheFreeAccessorySlotFirst(bool firstTaken, bool secondTaken, int expected)
    {
        ItemSlot ring = new(_items.Rules.ItemCatalog.ResolveId("slime_ring"), 1);
        ItemSlot worn = new(_items.Rules.ItemCatalog.ResolveId("blood_amulet"), 1);
        _inventory.SetSlot(BagSlot, in ring);
        if (firstTaken)
        {
            _inventory.SetSlot(PlayerInventoryLayout.Accessory1Slot, in worn);
        }

        if (secondTaken)
        {
            _inventory.SetSlot(PlayerInventoryLayout.Accessory2Slot, in worn);
        }

        InventoryActionPolicy.FindQuickMoveTargetSlot(_items.Rules, _inventory.Slots, BagSlot).Should().Be(expected);
    }
}
