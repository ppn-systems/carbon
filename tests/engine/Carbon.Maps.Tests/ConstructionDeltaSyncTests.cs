// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Networking;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class ConstructionDeltaSyncTests
{
    private const ulong OwnerId = 77;

    [Fact]
    public void ChunkDelta_SerializeAndImport_RestoresStructuresSitesAndOwnership()
    {
        ChunkWorld2D source = new(new ProceduralWorldGenerator(1337UL));
        ConstructionEngine service = WorldConstruction.Engine(source, ConstructionFixtures.Catalog, new BuildPermissionTable());
        (int wallX, int wallY, int benchX, int benchY) = FindBuildableSpot(service, source);
        BuildActor actor = new(OwnerId, wallX, wallY, ToolTier: 3);

        service.Sites.PlaceBlueprint(actor, wallX, wallY, StructureKind.WoodWall, StructureRotation.North).IsSuccess.Should().BeTrue();
        service.Sites.DeliverMaterials(actor, new FakeInventory().With("wood_log", 3), wallX, wallY);
        service.Sites.ApplyConstructionWork(actor, wallX, wallY, 1000f).Stage.Should().Be(ConstructionStage.Complete);
        service.Sites.PlaceBlueprint(actor, benchX, benchY, StructureKind.Workbench, StructureRotation.North).IsSuccess.Should().BeTrue();
        service.Sites.DeliverMaterials(actor, new FakeInventory().With("wood_log", 3), benchX, benchY);
        service.Sites.ApplyConstructionWork(actor, benchX, benchY, 1f).Code.Should().Be(BuildOutcomeCode.MaterialsNotDelivered);

        ChunkWorld2D restored = new(new ProceduralWorldGenerator(1337UL));
        foreach (ChunkDelta delta in source.Deltas)
        {
            restored.ImportDelta(ChunkDelta.Deserialize(delta.Serialize(currentTick: 0), currentTick: 0, TestStructures.Shipped));
        }

        restored.Buildings.TryGetStructure(wallX, wallY, out StructureTile wall).Should().BeTrue();
        wall.Type.Should().Be(StructureKind.WoodWall);
        restored.Records.TryGetRecord(wallX, wallY, out StructureRecord record).Should().BeTrue();
        record.OwnerId.Should().Be(OwnerId);
        restored.SiteBook.TryGetSiteAt(benchX + 1, benchY, out int anchorX, out int anchorY, out ConstructionSite site)
            .Should().BeTrue("the 2x1 bench blueprint reserves its second tile after import");
        (anchorX, anchorY).Should().Be((benchX, benchY));
        site.Stage.Should().Be(ConstructionStage.Blueprint);
        site.OwnerId.Should().Be(OwnerId);
        site.GetDelivered("wood_log").Should().Be(3);

        // The restored world keeps enforcing the lifecycle: the remaining 5 planks finish the frame.
        ConstructionEngine restoredService = WorldConstruction.Engine(restored, ConstructionFixtures.Catalog, new BuildPermissionTable());
        FakeInventory remaining = new FakeInventory().With("wood_log", 10);
        restoredService.Sites.DeliverMaterials(actor, remaining, benchX, benchY).Stage.Should().Be(ConstructionStage.Frame);
        remaining.CountOf("wood_log").Should().Be(7, "the bench costs 6 logs and 3 were delivered before the restart");
    }

    [Fact]
    public void ChunkDeltaPacketMapper_RoundTrip_PreservesSitesAndRecords()
    {
        ChunkDelta delta = new(-2, 3);
        ConstructionSite site = new(StructureKind.WoodBed, StructureRotation.East, OwnerId, new Footprint(-60, 101, 2, 1));
        site.WorkDone.Should().Be(0f);
        delta.Buildings.SetSite(4, 5, site);
        delta.Buildings.SetStructure(10, 10, TestStructures.Blueprint(StructureKind.Stove));
        delta.Buildings.SetStructureRecord(10, 10, new StructureRecord(OwnerId, 0, 0, StructureRotation.North, StructureKind.StoneFloor));
        delta.Buildings.SetStructureRecord(11, 10, new StructureRecord(OwnerId, 1, 0, StructureRotation.West, StructureKind.None));

        using FetchMapChunkReply packet = SentChunk.Of(delta);
        using FetchMapChunkReply received = FetchMapChunkReply.Deserialize(packet.Serialize());
        ChunkDelta decoded = ChunkDeltaPacketMapper.FromPacket(received, TestStructures.Shipped);

        decoded.Revision.Should().Be(delta.Revision);
        decoded.Buildings.Sites.Should().ContainKey(ChunkDelta.ToLocalIndex(4, 5));
        ConstructionSite decodedSite = decoded.Buildings.Sites[ChunkDelta.ToLocalIndex(4, 5)];
        decodedSite.Type.Should().Be(StructureKind.WoodBed);
        decodedSite.Rotation.Should().Be(StructureRotation.East);
        decodedSite.Footprint.Should().Be(new Footprint(-60, 101, 2, 1));
        decodedSite.OwnerId.Should().Be(OwnerId);
        decodedSite.Stage.Should().Be(ConstructionStage.Blueprint);
        decoded.Buildings.StructureRecords.Should().BeEquivalentTo(delta.Buildings.StructureRecords);
    }

    private static (int WallX, int WallY, int BenchX, int BenchY) FindBuildableSpot(ConstructionEngine service, ChunkWorld2D world)
    {
        (int spawnX, int spawnY) = world.SpawnTile;
        for (int radius = 0; radius < 64; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int x = spawnX + dx;
                    int y = spawnY + dy;
                    if (service.Placement.Validate(x, y, StructureKind.WoodWall, StructureRotation.North) == BuildOutcomeCode.Ok &&
                        service.Placement.Validate(x + 1, y, StructureKind.Workbench, StructureRotation.North) == BuildOutcomeCode.Ok &&
                        Chunk2D.ToChunkCoord(x) == Chunk2D.ToChunkCoord(x + 2))
                    {
                        return (x, y, x + 1, y);
                    }
                }
            }
        }

        throw new Xunit.Sdk.XunitException("No buildable spot near spawn.");
    }
}
