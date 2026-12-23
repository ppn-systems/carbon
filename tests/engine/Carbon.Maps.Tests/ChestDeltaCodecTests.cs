// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>ChunkDelta v1 chest persistence and generator migration tests (ADR-072, ADR-073).</summary>
public sealed class ChestDeltaCodecTests
{
    private static readonly StructureCatalog s_structures = StructureCatalog.LoadEmbedded();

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
        delta.SetChest(4, 9, chest);

        byte[] encoded = ChunkDeltaCodec.Serialize(delta, currentTick: 100UL);
        ChunkDelta decoded = ChunkDeltaCodec.Deserialize(encoded, currentTick: 100UL);

        decoded.TryGetChest(4, 9, out ChestState? loaded).Should().BeTrue();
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
    public void ChunkDelta_KeepsChestGems()
    {
        ChunkDelta delta = new(0, 0);
        ChestState chest = new();
        chest.SetSlot(3, new StoredItemSlot(ItemId: 405, Quantity: 1, Sockets: 0x0501));
        delta.SetChest(4, 9, chest);

        ChunkDelta decoded = ChunkDeltaCodec.Deserialize(ChunkDeltaCodec.Serialize(delta, currentTick: 1UL), currentTick: 1UL);

        decoded.TryGetChest(4, 9, out ChestState? loaded).Should().BeTrue();
        loaded!.GetSlot(3).Sockets.Should().Be(0x0501);
    }

    [Fact]
    public void ChunkDelta_WrittenByFormatVersion1_LoadsUnchanged()
    {
        StoredItemSlot gear = new(ItemId: 405, Quantity: 1, InstanceId: 77UL, Durability: 12.5f, UpgradeLevel: 4, EnchantLines: 0x0503_0201UL, EnchantCount: 4);
        // Written by the version 1 writer before sockets existed: chunk (2, 5) with one chest at (4, 9). Never regenerate it.
        byte[] v1 =
        [
            0x01, 0x01, 0x00, 0x02, 0x00, 0x00, 0x00, 0x05, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01,
            0x00, 0x24, 0x01, 0x01, 0x07, 0x95, 0x01, 0x01, 0x00, 0x00, 0x00, 0x4D, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x48, 0x41, 0x04, 0x00, 0x00, 0x00, 0x00, 0x01, 0x02, 0x03, 0x05,
            0x00, 0x00, 0x00, 0x00, 0x04,
        ];

        ChunkDelta decoded = ChunkDeltaCodec.Deserialize(v1, currentTick: 1UL);

        decoded.TryGetChest(4, 9, out ChestState? loaded).Should().BeTrue();
        loaded!.GetSlot(7).Should().Be(gear);
    }

    [Fact]
    public void MigrateTo_KeepsPlayerChest_DropsVillageChest()
    {
        s_structures.TryGet(StructureKind.WoodChest, out StructureDefinition def).Should().BeTrue();
        StructureTile chestTile = def.CreateTile();

        ChunkDelta oldDelta = ChunkDelta.CreateDeserialized(1, 2, ProceduralWorldGenerator.GeneratorVersion - 1);

        // Player-owned chest at (2, 3)
        oldDelta.SetStructure(2, 3, in chestTile);
        oldDelta.SetStructureRecord(2, 3, new StructureRecord(42UL, 0, 0, StructureRotation.North, StructureKind.WoodFloor));
        ChestState playerChest = new();
        playerChest.SetSlot(0, new StoredItemSlot(99, 5));
        oldDelta.SetChest(2, 3, playerChest);

        // Village-owned chest at (5, 6)
        oldDelta.SetStructure(5, 6, in chestTile);
        oldDelta.SetStructureRecord(5, 6, new StructureRecord(StructureOwners.Village, 0, 0, StructureRotation.North, StructureKind.WoodFloor));
        ChestState villageChest = new();
        villageChest.SetSlot(0, new StoredItemSlot(77, 3));
        oldDelta.SetChest(5, 6, villageChest);

        ChunkDelta migrated = oldDelta.MigrateTo(ProceduralWorldGenerator.GeneratorVersion);

        migrated.TryGetChest(2, 3, out ChestState? kept).Should().BeTrue();
        kept!.GetSlot(0).Should().Be(new StoredItemSlot(99, 5));

        migrated.TryGetChest(5, 6, out _).Should().BeFalse("village chests are regenerated on generator upgrade");
        migrated.Structures.Should().NotContainKey(ChunkDelta.ToLocalIndex(5, 6));
    }

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)3)]
    [InlineData((byte)8)]
    [InlineData((byte)9)]
    public void Deserialize_UnsupportedFormatVersion_ThrowsFormatException(byte version)
    {
        ChunkDelta source = new(0, 0);
        FurnaceState furnace = new() { InputItemId = 10, InputCount = 4, FuelItemId = 11, FuelCount = 2 };
        source.SetFurnace(1, 2, in furnace);

        byte[] payload = ChunkDeltaCodec.Serialize(source, currentTick: 50UL);
        payload[0] = version;

        Action act = () => _ = ChunkDeltaCodec.Deserialize(payload, currentTick: 50UL);

        act.Should().Throw<FormatException>();
    }
}
