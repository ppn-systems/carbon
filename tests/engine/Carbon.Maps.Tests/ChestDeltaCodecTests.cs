// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>Chest persistence in the chunk delta (ADR-072, ADR-073).</summary>
public sealed class ChestDeltaCodecTests
{
    [Fact]
    public void ChunkDelta_RoundTrips_ChestSlotsAndMetadata()
    {
        ChunkDelta delta = new(3, -4);
        ChestState chest = new();
        chest.SetSlot(0, new StoredItemSlot(ItemId: 12, Quantity: 35, FreshnessSeconds: 42.5f));
        chest.SetSlot(17, new StoredItemSlot(
            ItemId: 405,
            Quantity: 1,
            InstanceId: 987654321UL,
            Durability: 76.25f,
            UpgradeLevel: 8,
            FreshnessSeconds: 0f,
            EnchantLines: 0x0503_0201UL,
            EnchantCount: 4));
        delta.Contents.SetChest(4, 9, chest);

        byte[] encoded = ChunkDeltaCodec.Serialize(delta, currentTick: 100UL);
        ChunkDelta decoded = ChunkDeltaCodec.Deserialize(encoded, currentTick: 100UL, TestStructures.Shipped);

        decoded.Contents.TryGetChest(4, 9, out ChestState? loaded).Should().BeTrue();
        loaded.Should().NotBeNull();
        loaded!.OccupiedCount.Should().Be(2);

        StoredItemSlot stack = loaded.GetSlot(0);
        stack.ItemId.Should().Be(12);
        stack.Quantity.Should().Be(35);
        stack.FreshnessSeconds.Should().Be(42.5f);

        StoredItemSlot gear = loaded.GetSlot(17);
        gear.ItemId.Should().Be(405);
        gear.Quantity.Should().Be(1);
        gear.InstanceId.Should().Be(987654321UL);
        gear.Durability.Should().Be(76.25f);
        gear.UpgradeLevel.Should().Be(8);
        gear.EnchantLines.Should().Be(0x0503_0201UL);
        gear.EnchantCount.Should().Be(4);
    }

    [Fact]
    public void ChunkDelta_EmptiedChest_KeepsItsFillTime()
    {
        ChunkDelta delta = new(0, 0);
        delta.Contents.SetChest(4, 9, new ChestState { FilledAtUnixMs = 1_772_366_400_000L });

        ChunkDelta decoded = ChunkDeltaCodec.Deserialize(ChunkDeltaCodec.Serialize(delta, currentTick: 1UL), currentTick: 1UL, TestStructures.Shipped);

        decoded.Contents.TryGetChest(4, 9, out ChestState? loaded).Should().BeTrue("a looted crypt chest waits its hours across a restart");
        loaded!.IsEmpty.Should().BeTrue();
        loaded.FilledAtUnixMs.Should().Be(1_772_366_400_000L);
    }

    [Fact]
    public void ChunkDelta_KeepsChestGems()
    {
        ChunkDelta delta = new(0, 0);
        ChestState chest = new();
        chest.SetSlot(3, new StoredItemSlot(ItemId: 405, Quantity: 1, Sockets: 0x0501));
        delta.Contents.SetChest(4, 9, chest);

        ChunkDelta decoded = ChunkDeltaCodec.Deserialize(ChunkDeltaCodec.Serialize(delta, currentTick: 1UL), currentTick: 1UL, TestStructures.Shipped);

        decoded.Contents.TryGetChest(4, 9, out ChestState? loaded).Should().BeTrue();
        loaded!.GetSlot(3).Sockets.Should().Be(0x0501);
    }

    [Fact]
    public void Deserialize_AnotherFormat_IsRefused()
    {
        byte[] bytes = new ChunkDelta(2, 5).Serialize(currentTick: 1UL);
        bytes[0] = 1;

        Assert.Throws<FormatException>(() => ChunkDeltaCodec.Deserialize(bytes, currentTick: 1UL, TestStructures.Shipped));
    }

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)2)]
    [InlineData((byte)8)]
    [InlineData((byte)9)]
    public void Deserialize_UnsupportedFormatVersion_ThrowsFormatException(byte version)
    {
        ChunkDelta source = new(0, 0);
        FurnaceState furnace = new() { InputItemId = 10, InputCount = 4, FuelItemId = 11, FuelCount = 2 };
        source.Contents.SetFurnace(1, 2, in furnace);

        byte[] payload = ChunkDeltaCodec.Serialize(source, currentTick: 50UL);
        payload[0] = version;

        Action act = () => _ = ChunkDeltaCodec.Deserialize(payload, currentTick: 50UL, TestStructures.Shipped);

        act.Should().Throw<FormatException>();
    }
}
