// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

public sealed class InventoryContainerConsumeOneTests
{
    [Fact]
    public void ConsumeOne_MultiUnitStack_DecrementsAndKeepsSlotOccupied()
    {
        InventoryContainer inventory = new(4);
        inventory.SetSlot(1, new ItemSlot(10U, 3));

        inventory.TryConsumeOne(1, out ItemSlot updated).Should().BeTrue();
        updated.Quantity.Should().Be(2);
        inventory.GetSlot(1).Quantity.Should().Be(2);
        inventory.OccupiedSlotCount.Should().Be(1);
    }

    [Fact]
    public void ConsumeOne_SingleUnitStack_ClearsSlotAndDecrementsOccupiedCount()
    {
        InventoryContainer inventory = new(4);
        inventory.SetSlot(1, new ItemSlot(10U, 1));

        inventory.TryConsumeOne(1, out ItemSlot updated).Should().BeTrue();
        updated.IsEmpty.Should().BeTrue();
        inventory.GetSlot(1).IsEmpty.Should().BeTrue();
        inventory.OccupiedSlotCount.Should().Be(0);
    }

    [Fact]
    public void ConsumeOne_EmptySlot_ReturnsFalse()
    {
        InventoryContainer inventory = new(4);

        inventory.TryConsumeOne(0, out ItemSlot updated).Should().BeFalse();
        updated.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void ConsumeOne_OutOfRangeSlot_Throws()
    {
        InventoryContainer inventory = new(4);

        Action act = () => inventory.TryConsumeOne(4, out _);
        _ = act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
