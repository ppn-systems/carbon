// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Perishables count down between the server's updates (ADR-016) without writing or copying the bag each frame.</summary>
public sealed class PerishableCountdownTests : IAsyncDisposable
{
    private readonly MultiplayerSession _client = new(new DesktopOptions());
    private readonly InventorySession _inventory;

    public PerishableCountdownTests() =>
        _inventory = (InventorySession)typeof(MultiplayerSession)
            .GetField("_inventory", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_client)!;

    public async ValueTask DisposeAsync() => await _client.DisposeAsync().ConfigureAwait(false);

    [Fact]
    public void Frames_WithAPerishableInTheBag_AllocateNothing()
    {
        this.Push(slot: 0, freshness: 100f);
        _inventory.AgePerishableSlotsLocked(0.1f);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20; i++)
        {
            _inventory.AgePerishableSlotsLocked(0.1f);
        }

        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0L);
    }

    [Fact]
    public void BothReads_TakeTheSecondsOff_AndNeverReachZero()
    {
        this.Push(slot: 0, freshness: 10f);
        _inventory.AgePerishableSlotsLocked(4f);
        ItemSlot[] copy = new ItemSlot[_inventory.Container.Capacity];

        _inventory.CopySlots(copy);

        _inventory.GetSlot(0).FreshnessSeconds.Should().Be(6f);
        copy[0].FreshnessSeconds.Should().Be(6f);
        _inventory.AgePerishableSlotsLocked(30f);
        _inventory.GetSlot(0).FreshnessSeconds.Should().Be(0.01f, "zero means not perishable");
    }

    [Fact]
    public void AServerUpdateOfAnotherSlot_KeepsTheCountedSeconds_AndTakesNoneOffTheNewOne()
    {
        this.Push(slot: 0, freshness: 10f);
        _inventory.AgePerishableSlotsLocked(4f);

        this.Push(slot: 1, freshness: 20f);

        _inventory.GetSlot(0).FreshnessSeconds.Should().Be(6f);
        _inventory.GetSlot(1).FreshnessSeconds.Should().Be(20f);
    }

    private void Push(ushort slot, float freshness)
    {
        using InventorySlotChanged change = new() { SlotIndex = slot, ItemId = 1, Count = 1, FreshnessSeconds = freshness };
        _inventory.OnSlotChanged(change);
    }
}
