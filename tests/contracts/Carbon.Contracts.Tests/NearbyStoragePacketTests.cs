// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Items;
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
    public void Opcodes_SitInTheChestBand_AndAreDistinct()
    {
        ushort[] codes =
        [
            ItemOpCode.ChestOpen, ItemOpCode.ChestTransfer, ItemOpCode.ChestStatus, ItemOpCode.QuickStack,
            ItemOpCode.StorageWatch, ItemOpCode.NearbyStorage, ItemOpCode.QuickStackResult,
        ];
        codes.Should().AllSatisfy(c => c.Should().BeInRange(0x40D0, 0x40DF));
        codes.Distinct().Should().HaveCount(codes.Length);
    }

    [Fact]
    public void Requests_RoundTrip()
    {
        using QuickStackRequest stack = new() { ExcludedSlots = 0x8000_0000_0000_0401UL };
        using QuickStackRequest stackCopy = QuickStackRequest.Deserialize(stack.Serialize());
        using StorageWatchRequest watch = new() { Purpose = StorageWatchPurpose.Building };
        using StorageWatchRequest watchCopy = StorageWatchRequest.Deserialize(watch.Serialize());

        stackCopy.ExcludedSlots.Should().Be(0x8000_0000_0000_0401UL);
        watchCopy.Purpose.Should().Be(StorageWatchPurpose.Building);
    }

    [Fact]
    public void Replies_RoundTrip_PopulatedAndEmpty()
    {
        using NearbyStorage totals = new() { ItemIds = [21, 504], Totals = [40, 100_000] };
        using NearbyStorage totalsCopy = NearbyStorage.Deserialize(totals.Serialize());
        using NearbyStorage none = new();
        using NearbyStorage noneCopy = NearbyStorage.Deserialize(none.Serialize());
        using QuickStackResult moved = new() { Moved = 1234 };
        using QuickStackResult movedCopy = QuickStackResult.Deserialize(moved.Serialize());

        totalsCopy.ItemIds.Should().Equal([21, 504]);
        totalsCopy.Totals.Should().Equal([40, 100_000]);
        noneCopy.ItemIds.Should().BeEmpty();
        noneCopy.Totals.Should().BeEmpty();
        movedCopy.Moved.Should().Be(1234);
    }
}
