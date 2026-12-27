// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Networking;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>Every group a chunk sends arrives as it left, through the bytes of its packet.</summary>
public sealed class ChunkDeltaWireTests
{
    [Fact]
    public void Packet_EverySentGroup_ArrivesThroughItsBytes()
    {
        ChunkDelta server = new(-3, 7);
        server.Props.SetPropState(1, 2, PropDestructibility.Remaining(12.5f, false), 0UL, new TreeGrowth(TreeGrowthStage.Sapling, MapPropKind.OakTree));
        server.Props.SetPlanted(3, 4, MapPropKind.OakTree);
        StructureTile wall = TestStructures.Blueprint(StructureKind.WoodWall);
        server.Buildings.SetStructure(5, 6, in wall);
        server.Buildings.SetSite(7, 8, new ConstructionSite(StructureKind.StoneWall, StructureRotation.East, 42UL, new Footprint(-89, 232, 2, 1))
        {
            Stage = ConstructionStage.Frame,
            WorkDone = 37.5f,
        });
        server.Buildings.SetStructureRecord(9, 10, new(ulong.MaxValue, 1, 2, StructureRotation.South, StructureKind.WoodFloor));
        server.Buildings.SetNoRoof(11, 12, noRoof: true);
        server.RestoreRevision(99U);

        using FetchMapChunkReply sent = SentChunk.Of(server);
        using FetchMapChunkReply received = FetchMapChunkReply.Deserialize(sent.Serialize());
        ChunkDelta client = ChunkDeltaPacketMapper.FromPacket(received, TestStructures.Shipped);

        (client.ChunkX, client.ChunkY, client.Revision).Should().Be((-3, 7, 99U));
        int prop = ChunkDelta.ToLocalIndex(1, 2);
        client.Props.PropStates.Should().ContainSingle().Which.Value.CurrentDurability.Should().Be(12.5f);
        client.Props.GrowthStageAt(prop).Should().Be(TreeGrowthStage.Sapling);
        client.Props.PlantedProps.Should().ContainSingle().Which.Should().Be(new System.Collections.Generic.KeyValuePair<int, MapPropKind>(
            ChunkDelta.ToLocalIndex(3, 4), MapPropKind.OakTree));
        client.Buildings.Structures[ChunkDelta.ToLocalIndex(5, 6)].Should().Be(wall);
        ConstructionSite site = client.Buildings.Sites[ChunkDelta.ToLocalIndex(7, 8)];
        (site.Type, site.Rotation, site.OwnerId, site.Footprint, site.Stage, site.WorkDone).Should().Be(
            (StructureKind.StoneWall, StructureRotation.East, 42UL, new Footprint(-89, 232, 2, 1), ConstructionStage.Frame, 37.5f));
        StructureRecord record = client.Buildings.StructureRecords[ChunkDelta.ToLocalIndex(9, 10)];
        (record.OwnerId, record.AnchorOffsetX, record.AnchorOffsetY, record.Rotation, record.FloorBeneath).Should().Be(
            (ulong.MaxValue, 1, 2, StructureRotation.South, StructureKind.WoodFloor));
        client.Buildings.NoRoofTiles.Should().ContainSingle().Which.Should().Be(ChunkDelta.ToLocalIndex(11, 12));
    }
}
