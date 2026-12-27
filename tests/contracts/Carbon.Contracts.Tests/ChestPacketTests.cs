// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Items.Storage.C2S;
using Carbon.Contracts.Items.Storage.S2C;
using FluentAssertions;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of storage chests (ADR-072).</summary>
public sealed class ChestPacketTests
{
    [Fact]
    public void WireProtocol_Version_IsOne() => WireProtocol.Version.Should().Be(1);

    [Fact]
    public void OpenChest_RoundTrips()
    {
        using OpenChest open = new() { TileX = -14, TileY = 29, Open = true };
        using OpenChest copy = OpenChest.Deserialize(open.Serialize());

        copy.TileX.Should().Be(-14);
        copy.TileY.Should().Be(29);
        copy.Open.Should().BeTrue();
    }

    [Fact]
    public void TransferChestItem_RoundTrips()
    {
        using TransferChestItem transfer = new()
        {
            TileX = 102,
            TileY = -55,
            ChestSlot = 17,
            Take = true,
            BagSlot = 4,
            Quantity = 25,
            ExpectedItemId = 312,
        };
        using TransferChestItem copy = TransferChestItem.Deserialize(transfer.Serialize());

        copy.TileX.Should().Be(102);
        copy.TileY.Should().Be(-55);
        copy.ChestSlot.Should().Be(17);
        copy.Take.Should().BeTrue();
        copy.BagSlot.Should().Be(4);
        copy.Quantity.Should().Be(25);
        copy.ExpectedItemId.Should().Be(312);
    }

    [Fact]
    public void ChestChangedEvent_RoundTrips_PopulatedAndEmpty()
    {
        using ChestChangedEvent populated = new()
        {
            Status = OpStatus.Ok,
            TileX = 8,
            TileY = -3,
            Capacity = 18,
            SlotIndices = [0, 17],
            ItemIds = [21, 504],
            Quantities = [40, 1],
            Durabilities = [0f, 87.5f],
            UpgradeLevels = [0, 9],
            FreshnessSeconds = [120.25f, 0f],
            EnchantLines = [0UL, 0x0403_0201UL],
            EnchantCounts = [0, 3],
        };
        using ChestChangedEvent populatedCopy = ChestChangedEvent.Deserialize(populated.Serialize());

        populatedCopy.Status.Should().Be(OpStatus.Ok);
        populatedCopy.TileX.Should().Be(8);
        populatedCopy.TileY.Should().Be(-3);
        populatedCopy.Capacity.Should().Be(18);
        populatedCopy.SlotIndices.Should().Equal([0, 17]);
        populatedCopy.ItemIds.Should().Equal([21, 504]);
        populatedCopy.Quantities.Should().Equal([40, 1]);
        populatedCopy.Durabilities.Should().Equal([0f, 87.5f]);
        populatedCopy.UpgradeLevels.Should().Equal([0, 9]);
        populatedCopy.FreshnessSeconds.Should().Equal([120.25f, 0f]);
        populatedCopy.EnchantLines.Should().Equal([0UL, 0x0403_0201UL]);
        populatedCopy.EnchantCounts.Should().Equal([0, 3]);

        using ChestChangedEvent empty = new()
        {
            Status = OpStatus.NotFound,
            TileX = 8,
            TileY = -3,
            Capacity = 18,
        };
        using ChestChangedEvent emptyCopy = ChestChangedEvent.Deserialize(empty.Serialize());

        emptyCopy.Status.Should().Be(OpStatus.NotFound);
        emptyCopy.Capacity.Should().Be(18);
        emptyCopy.SlotIndices.Should().BeEmpty();
        emptyCopy.ItemIds.Should().BeEmpty();
        emptyCopy.Quantities.Should().BeEmpty();
    }
}
