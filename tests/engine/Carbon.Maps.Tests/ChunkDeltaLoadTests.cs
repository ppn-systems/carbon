// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>Loading stored deltas, one row at a time, costs in proportion to the number of rows.</summary>
public sealed class ChunkDeltaLoadTests
{
    [Fact]
    public void Set_ManyRows_CopiesTheSetOnceWhenItIsRead()
    {
        ChunkDeltaStore store = new();
        for (int i = 0; i < 500; i++)
        {
            store.Set(new ChunkDelta(i, 0));
        }

        store.All.Length.Should().Be(500);
        store.All.Length.Should().Be(500);
        store.SnapshotBuilds.Should().Be(1);

        store.Set(new ChunkDelta(500, 0));
        store.All.Length.Should().Be(501);
        store.SnapshotBuilds.Should().Be(2);
    }

    [Fact]
    public void ApplyChunk_AnEmptyRow_StillRemovesWhatTheChunkHeld()
    {
        SiteBook sites = new();
        RecordBook records = new();
        sites.ImportSite(StructureKind.WoodWall, StructureRotation.North, Footprint.Tile(33, 34), ConstructionStage.Blueprint, 0f);
        records.SetRecord(40, 40, new StructureRecord(7UL, 0, 0, StructureRotation.North, StructureKind.WoodWall));

        sites.ApplyChunk(0, 0, new System.Collections.Generic.Dictionary<int, ConstructionSite>());
        records.ApplyChunk(0, 0, new System.Collections.Generic.Dictionary<int, StructureRecord>());
        sites.Count.Should().Be(1, "another chunk's row leaves this one alone");

        sites.ApplyChunk(1, 1, new System.Collections.Generic.Dictionary<int, ConstructionSite>());
        records.ApplyChunk(1, 1, new System.Collections.Generic.Dictionary<int, StructureRecord>());
        sites.Count.Should().Be(0);
        records.Count.Should().Be(0);
    }
}
