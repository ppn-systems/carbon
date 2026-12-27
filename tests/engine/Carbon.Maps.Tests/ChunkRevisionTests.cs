// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>A client compares revisions, so a chunk raises its revision for what is sent and for nothing else.</summary>
public sealed class ChunkRevisionTests
{
    [Fact]
    public void ChangingWhatIsSent_RaisesTheRevision()
    {
        ChunkDelta delta = new(0, 0);

        Raises(delta, () => delta.Props.SetPlanted(1, 1, MapPropKind.OakTree));
        Raises(delta, () => delta.Props.SetPropState(1, 1, default, 0UL, default));
        Raises(delta, () => delta.Buildings.SetStructure(2, 2, TestStructures.Blueprint(StructureKind.WoodWall)));
        Raises(delta, () => delta.Buildings.SetSite(3, 3, new ConstructionSite(StructureKind.WoodBed, StructureRotation.East, 1UL, new Footprint(3, 3, 2, 1))));
        Raises(delta, () => delta.Buildings.SetStructureRecord(4, 4, new StructureRecord(1UL, 0, 0, StructureRotation.North, StructureKind.None)));
        Raises(delta, () => delta.Buildings.SetNoRoof(5, 5, noRoof: true));
        Raises(delta, () => delta.Buildings.RemoveStructureRecord(4, 4));
        Raises(delta, () => delta.Buildings.RemoveSite(3, 3));
        Raises(delta, () => delta.Buildings.RemoveStructure(2, 2));
    }

    [Fact]
    public void ChangingWhatStaysOnTheServer_LeavesTheRevision()
    {
        ChunkDelta delta = new(0, 0);

        delta.Contents.SetFurnace(1, 1, new FurnaceState { InputItemId = 7, InputCount = 1 });
        delta.Contents.SetChest(2, 2, new ChestState());
        delta.Contents.SetStructureName(3, 3, "Home");
        delta.Battle.SetRuin(4, 4, new DefenceRuin(StructureKind.WoodWall, StructureRotation.North, 1UL, Footprint.Tile(4, 4), [default], default));
        delta.Battle.SetDefenceMark(5, 5, new DefenceMark(1UL, Guid.NewGuid(), IsActive: true, IsHornOwed: false, 0UL));
        _ = delta.Battle.RemoveRuin(4, 4);

        delta.Revision.Should().Be(0U);
    }

    private static void Raises(ChunkDelta delta, Action change)
    {
        uint before = delta.Revision;
        change();
        delta.Revision.Should().BeGreaterThan(before);
    }
}
