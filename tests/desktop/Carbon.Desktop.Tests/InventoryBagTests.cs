// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The bag on its own: what a change leaves for the readers, and whether the whole bag has arrived.</summary>
public sealed class InventoryBagTests
{
    private readonly InventoryBag _bag = new(new ReplicatedWorld());

    [Fact]
    public void PutLocked_IsReadAtOnceWithoutTheLock()
    {
        ItemSlot wood = new(1, 3);

        _bag.PutLocked(4, in wood).Should().BeTrue();

        _bag.GetSlot(4).Quantity.Should().Be(3);
        _bag.HasArrived.Should().BeFalse("one slot is not the whole bag");
    }

    [Fact]
    public void PutLocked_PastTheBag_ChangesNothing()
    {
        ItemSlot wood = new(1, 3);

        _bag.PutLocked(PlayerInventoryLayout.TotalCapacity, in wood).Should().BeFalse();

        _bag.GetSlot(PlayerInventoryLayout.TotalCapacity).IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void ReplaceLocked_TheWholeBagHasArrivedAndIsRead()
    {
        InventoryContainer whole = new(PlayerInventoryLayout.TotalCapacity);
        ItemSlot wood = new(1, 3);
        whole.SetSlot(7, in wood);

        _bag.ReplaceLocked(whole);

        _bag.HasArrived.Should().BeTrue();
        _bag.GetSlot(7).Quantity.Should().Be(3);
    }

    [Fact]
    public void ExpectLocked_KeepsTheSlotsAndWaitsForTheBag()
    {
        _bag.ReplaceLocked(Holding(1, 3));

        _bag.ExpectLocked();

        _bag.HasArrived.Should().BeFalse();
        _bag.GetSlot(0).Quantity.Should().Be(3);
    }

    [Fact]
    public void ForgetLocked_EmptiesWhatReadersSee()
    {
        _bag.ReplaceLocked(Holding(1, 3));

        _bag.ForgetLocked();

        _bag.HasArrived.Should().BeFalse();
        _bag.GetSlot(0).IsEmpty.Should().BeTrue();
        Span<ItemSlot> slots = stackalloc ItemSlot[1];
        _bag.CopySlots(slots);
        slots[0].IsEmpty.Should().BeTrue();
    }

    private static InventoryContainer Holding(ushort itemId, ushort quantity)
    {
        InventoryContainer whole = new(PlayerInventoryLayout.TotalCapacity);
        ItemSlot slot = new(itemId, quantity);
        whole.SetSlot(0, in slot);
        return whole;
    }
}
