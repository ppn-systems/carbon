// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Storage;
using Carbon.Contracts.Items.Storage.C2S;
using Carbon.Contracts.Items.Storage.S2C;
using FluentAssertions;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of crafting from nearby chests and quick stack (ADR-123).</summary>
public sealed class NearbyStoragePacketTests
{
    [Fact]
    public void Requests_RoundTrip()
    {
        using QuickStackItems stack = new() { ExcludedSlots = 0x8000_0000_0000_0401UL };
        using QuickStackItems stackCopy = QuickStackItems.Deserialize(stack.Serialize());
        using WatchStorage watch = new() { Purpose = StorageWatchPurpose.Building };
        using WatchStorage watchCopy = WatchStorage.Deserialize(watch.Serialize());

        stackCopy.ExcludedSlots.Should().Be(0x8000_0000_0000_0401UL);
        watchCopy.Purpose.Should().Be(StorageWatchPurpose.Building);
    }

    [Fact]
    public void Replies_RoundTrip_PopulatedAndEmpty()
    {
        using NearbyStorageChangedEvent totals = new() { ItemIds = [21, 504], Totals = [40, 100_000] };
        using NearbyStorageChangedEvent totalsCopy = NearbyStorageChangedEvent.Deserialize(totals.Serialize());
        using NearbyStorageChangedEvent none = new();
        using NearbyStorageChangedEvent noneCopy = NearbyStorageChangedEvent.Deserialize(none.Serialize());
        using QuickStackItemsReply moved = new() { Moved = 1234 };
        using QuickStackItemsReply movedCopy = QuickStackItemsReply.Deserialize(moved.Serialize());

        totalsCopy.ItemIds.Should().Equal([21, 504]);
        totalsCopy.Totals.Should().Equal([40, 100_000]);
        noneCopy.ItemIds.Should().BeEmpty();
        noneCopy.Totals.Should().BeEmpty();
        movedCopy.Moved.Should().Be(1234);
    }
}
