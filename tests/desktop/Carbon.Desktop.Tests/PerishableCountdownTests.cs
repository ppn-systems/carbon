// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Perishables count down between the server's updates (ADR-016) without writing or copying the bag each frame.</summary>
public sealed class PerishableCountdownTests : IAsyncDisposable
{
    private readonly MultiplayerSession _client = new(new ServerOptions(), new PathOptions());
    private readonly InventorySession _inventory;
    private readonly InventoryBag _bag;

    public PerishableCountdownTests()
    {
        _inventory = this.Part<InventorySession>("_inventory");
        _bag = this.Part<InventoryBag>("_bag");
    }

    public async ValueTask DisposeAsync() => await _client.DisposeAsync().ConfigureAwait(false);

    [Fact]
    public void Frames_WithAPerishableInTheBag_AllocateNothing()
    {
        this.Push(slot: 0, freshness: 100f);

        AllocationResult window = AllocationProbe.Measure(20, warmupIterations: 60, _ => _bag.AgeLocked(0.1f));

        window.Bytes.Should().Be(0L, window.ToString());
    }

    [Fact]
    public void BothReads_TakeTheSecondsOff_AndNeverReachZero()
    {
        this.Push(slot: 0, freshness: 10f);
        _bag.AgeLocked(4f);
        ItemSlot[] copy = new ItemSlot[_bag.Container.Capacity];

        _bag.CopySlots(copy);

        _bag.GetSlot(0).FreshnessSeconds.Should().Be(6f);
        copy[0].FreshnessSeconds.Should().Be(6f);
        _bag.AgeLocked(30f);
        _bag.GetSlot(0).FreshnessSeconds.Should().Be(0.01f, "zero means not perishable");
    }

    [Fact]
    public void AServerUpdateOfAnotherSlot_KeepsTheCountedSeconds_AndTakesNoneOffTheNewOne()
    {
        this.Push(slot: 0, freshness: 10f);
        _bag.AgeLocked(4f);

        this.Push(slot: 1, freshness: 20f);

        _bag.GetSlot(0).FreshnessSeconds.Should().Be(6f);
        _bag.GetSlot(1).FreshnessSeconds.Should().Be(20f);
    }

    private T Part<T>(string field) =>
        (T)typeof(MultiplayerSession).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_client)!;

    private void Push(ushort slot, float freshness)
    {
        using InventorySlotChanged change = new() { SlotIndex = slot, ItemId = 1, Count = 1, FreshnessSeconds = freshness };
        _inventory.OnSlotChanged(change);
    }
}
