// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Streaming;
using Carbon.Progression.Characters;
using Carbon.Progression.Serialization;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// Stored blobs written by the codecs as they were before the readers of older formats went (ADR-119): each loads and
/// writes back byte for byte. The chunk blobs are format 8; the one with every section pins each of them. A format change
/// replaces these bytes and raises the schema version.
/// </summary>
public sealed class StoredFormatTests
{
    private const string Progression = "0205000000000000000101000300020068E5CF8B010000000700000001000309000000000100000000000000000000000000";
    private const string Inventory = "0228000100050001000000010000004D000000000000000000344300000000000000000000000000000000";
    private const string Chunk =
        "08010003000000FCFFFFFF00000000000000000000000000000000000000000000010024010100000000000000000011950101000000B168DE3A0000000000809842080000000001020305000000000400000000";

    // One entry or more in every section a chunk can store.
    internal const string ChunkWithEverySection =
        "08010003000000FCFFFFFF080000000200220003000000000000484201200300000000230001000020410000A04100BC020000020101002500010000000016430100260001010201012A0000" +
        "0000000000000040400108776F6F645F6C6F6701000000010025002A00000000000000000002052B000000000000000100230001010022000068E5CF8B0100000100240001000001010027000A000400" +
        "0B0002000C000100020005000700010100280001000A45A99C0100000003950101000000090000000000000000809842080000C03F0102030500000000040105010025000653746F7265730100" +
        "29001A032A0000000000000001010A0004000B0002000C00010002000500070001062C0000000000000001002A002A0000000000000033221100554477668899AABBCCDDEEFF0190010000";

    [Fact]
    public void Progression_StoredBlob_LoadsAndWritesBackUnchanged()
    {
        CharacterProgressionState state = new();

        CharacterProgressionBinaryCodec.TryDeserializeInto(Convert.FromHexString(Progression), state).Should().BeTrue();

        state.GetSkillRank(1).Should().Be(3);
        state.GetEquippedSkill(2).Should().Be(1);
        CharacterProgressionBinaryCodec.Serialize(state).Should().Equal(Convert.FromHexString(Progression));
    }

    [Fact]
    public void Inventory_StoredBlob_LoadsAndWritesBackUnchanged()
    {
        InventoryContainer bag = new(40);

        InventoryBinaryCodec.TryDeserializeInto(Convert.FromHexString(Inventory), bag).Should().BeTrue();

        InventoryBinaryCodec.Serialize(bag).Should().Equal(Convert.FromHexString(Inventory));
    }

    [Fact]
    public void Chunk_StoredBlob_LoadsAndWritesBackUnchanged()
    {
        ChunkDelta delta = ChunkDeltaCodec.Deserialize(Convert.FromHexString(Chunk), currentTick: 100UL, TestStructures.Shipped);

        delta.Contents.TryGetChest(4, 9, out _).Should().BeTrue();
        ChunkDeltaCodec.Serialize(delta, currentTick: 100UL).Should().Equal(Convert.FromHexString(Chunk));
    }

    [Fact]
    public void Chunk_WithEverySection_LoadsAndWritesBackUnchanged()
    {
        ChunkDelta delta = ChunkDeltaCodec.Deserialize(Convert.FromHexString(ChunkWithEverySection), currentTick: 100UL, TestStructures.Shipped);

        delta.Props.PropStates.Should().HaveCount(2);
        delta.Props.PendingRespawnCount.Should().Be(2);
        delta.Props.PlantedProps.Should().ContainSingle();
        delta.Props.Restores.Count.Should().Be(1);
        delta.Buildings.NoRoofTiles.Should().ContainSingle();
        delta.Buildings.Structures.Should().ContainSingle();
        delta.Buildings.Sites.Should().ContainSingle();
        delta.Buildings.StructureRecords.Should().ContainSingle();
        delta.Contents.Furnaces.Should().ContainSingle();
        delta.Contents.TryGetChest(8, 1, out _).Should().BeTrue();
        delta.Contents.StructureNameAt(5, 1).Should().Be("Stores");
        delta.Battle.Ruins.Should().ContainSingle();
        delta.Battle.DefenceMarks.Should().ContainSingle();
        ChunkDeltaCodec.Serialize(delta, currentTick: 100UL).Should().Equal(Convert.FromHexString(ChunkWithEverySection));
    }
}
