// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Networking;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// A stored or replicated structure holds what can change on its tile; what it is comes from the catalog of the world
/// that loads it.
/// </summary>
public sealed class StoredStructureTests
{
    private const ulong Seed = 1337UL;

    [Fact]
    public void Deserialize_EveryShippedKind_RestoresTheWholeTileAndTheSameWalkableGround()
    {
        ChunkWorld2D before = new(SharedGenerators.ForSeed(Seed));
        List<(int X, int Y)> placed = PlaceEveryKind(before);

        ChunkWorld2D after = new(SharedGenerators.ForSeed(Seed));
        foreach (ChunkDelta delta in before.Deltas)
        {
            after.ImportDelta(ChunkDelta.Deserialize(delta.Serialize(currentTick: 0UL), currentTick: 0UL, TestStructures.Shipped));
        }

        int passable = 0;
        foreach ((int x, int y) in placed)
        {
            before.Buildings.TryGetStructure(x, y, out StructureTile expected).Should().BeTrue();
            after.Buildings.TryGetStructure(x, y, out StructureTile actual).Should().BeTrue();
            actual.Should().Be(expected);
            after.Buildings.IsSolidAt(x, y).Should().Be(before.Buildings.IsSolidAt(x, y), "{0} must be walked as before", expected.Type);
            passable += expected.Passability == StructurePassability.Impassable ? 0 : 1;
        }

        passable.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Deserialize_KindTheCatalogDoesNotKnow_LeavesItOutWithItsRecordAndCountsIt()
    {
        ChunkDelta delta = new(0, 0);
        delta.Buildings.SetStructure(1, 1, TestStructures.Blueprint(StructureKind.WoodWall));
        delta.Buildings.SetStructure(2, 1, TestStructures.Blueprint(StructureKind.StoneWall));
        delta.Buildings.SetStructureRecord(1, 1, new(7UL, 0, 0, StructureRotation.North, StructureKind.None));
        delta.Contents.SetStructureName(1, 1, "Gate");
        StructureCatalog without = Edit(StructureKind.WoodWall, (structures, wall) => structures.Remove(wall));

        ChunkDelta loaded = ChunkDelta.Deserialize(delta.Serialize(currentTick: 0UL), currentTick: 0UL, without);

        loaded.Buildings.LeftOutStructureCount.Should().Be(1);
        loaded.Buildings.Structures.Should().ContainSingle().Which.Value.Type.Should().Be(StructureKind.StoneWall);
        loaded.Buildings.StructureRecords.Should().BeEmpty();
        loaded.Contents.StructureNameAt(1, 1).Should().BeEmpty();
    }

    [Fact]
    public void Deserialize_DurabilityAboveTheMaximumOfTheCatalog_IsLoweredToIt()
    {
        ChunkDelta delta = new(0, 0);
        delta.Buildings.SetStructure(1, 1, TestStructures.Blueprint(StructureKind.WoodWall));
        StructureCatalog weaker = Edit(StructureKind.WoodWall, (_, wall) => wall["hitPoints"] = 5);

        ChunkDelta loaded = ChunkDelta.Deserialize(delta.Serialize(currentTick: 0UL), currentTick: 0UL, weaker);

        StructureTile tile = loaded.Buildings.Structures[ChunkDelta.ToLocalIndex(1, 1)];
        (tile.CurrentDurability, tile.MaxDurability).Should().Be((5f, 5f));
    }

    [Fact]
    public void FromPacket_EditedCatalog_BuildsTheTileOfThatCatalog()
    {
        StructureCatalog edited = Edit(StructureKind.WoodWall, (_, wall) =>
        {
            wall["passability"] = "Standable";
            wall["hitPoints"] = 777;
        });
        ChunkDelta delta = new(0, 0);
        delta.Buildings.SetStructure(1, 1, TestStructures.Blueprint(StructureKind.WoodWall));

        using FetchMapChunkReply packet = SentChunk.Of(delta);
        StructureTile tile = ChunkDeltaPacketMapper.FromPacket(packet, edited).Buildings.Structures[ChunkDelta.ToLocalIndex(1, 1)];

        tile.IsSolid.Should().BeFalse();
        tile.MaxDurability.Should().Be(777f);
    }

    [Fact]
    public void ForcePlaceStructure_EditedCatalog_PlacesItsTileAndNothingForAnUnknownKind()
    {
        StructureCatalog edited = Edit(StructureKind.WoodWall, (_, wall) => wall["passability"] = "Standable");
        BuildingGrid grid = new(edited, PieceListeners.None);

        grid.ForcePlaceStructure(1, 1, StructureKind.WoodWall);

        grid.IsSolidAt(1, 1).Should().BeFalse();

        BuildingGrid without = new(Edit(StructureKind.WoodWall, (structures, wall) => structures.Remove(wall)), PieceListeners.None);
        int revision = without.Revision;
        without.ForcePlaceStructure(1, 1, StructureKind.WoodWall);

        without.StructureCount.Should().Be(0);
        without.Revision.Should().Be(revision);
    }

    private static List<(int X, int Y)> PlaceEveryKind(ChunkWorld2D world)
    {
        List<(int X, int Y)> placed = [];
        foreach (StructureDefinition definition in TestStructures.Shipped.Definitions)
        {
            // Two tiles apart, so no wall joins a neighbour; every other one is damaged, and doors stand held open.
            (int x, int y) = (placed.Count % 16 * 2, placed.Count / 16 * 2);
            StructureTile tile = definition.CreateTile();
            if (placed.Count % 2 == 1)
            {
                tile = tile.ApplyDamage(tile.MaxDurability / 2f);
            }

            if (tile.Category == StructureCategory.Door)
            {
                tile = tile.WithDoorState(DoorState.HoldOpen);
            }

            world.Buildings.PlaceStructure(x, y, in tile);
            placed.Add((x, y));
        }

        return placed;
    }

    private static StructureCatalog Edit(StructureKind kind, System.Action<JsonArray, JsonObject> change)
    {
        string id = TestStructures.Shipped.TryGet(kind, out StructureDefinition definition) ? definition.Id : string.Empty;
        using Stream stream = typeof(StructureCatalog).Assembly.GetManifestResourceStream(StructureCatalog.EmbeddedResourceName)!;
        JsonNode root = JsonNode.Parse(stream, documentOptions: new() { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true })!;
        JsonArray structures = root["structures"]!.AsArray();
        foreach (JsonNode? entry in structures)
        {
            if ((string?)entry!["id"] == id)
            {
                change(structures, entry.AsObject());
                break;
            }
        }

        return StructureCatalog.Parse(root.ToJsonString());
    }
}
