// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class BuildingPlanStampTests
{
    private readonly ChunkWorld2D _world = new(new ProceduralWorldGenerator(1337UL));

    [Fact]
    public void PlanStampOf_APieceComesAndGoes_GrowsEachTime()
    {
        BuildingGrid grid = _world.Buildings;
        long empty = Stamp(grid);

        grid.ForcePlaceStructure(5, 5, StructureKind.WoodWall);
        long built = Stamp(grid);
        grid.TryDemolishStructure(5, 5);

        built.Should().BeGreaterThan(empty);
        Stamp(grid).Should().BeGreaterThan(built);
    }

    [Fact]
    public void PlanStampOf_TheSameDeltaAgain_StaysAsItIs()
    {
        BuildingGrid grid = _world.Buildings;
        ChunkDelta delta = new(0, 0);
        delta.Buildings.SetNoRoof(3, 3, noRoof: true);
        grid.ForcePlaceStructure(5, 5, StructureKind.WoodWall);
        grid.TryGetStructure(5, 5, out Carbon.Maps.Building.Structures.StructureTile wall);
        delta.Buildings.SetStructure(5, 5, in wall);
        _world.ImportDelta(delta).Should().BeTrue();
        long once = Stamp(grid);

        _world.ImportDelta(delta).Should().BeTrue();

        Stamp(grid).Should().Be(once);
    }

    [Fact]
    public void PlanStampOf_AChangeInAnotherCell_StaysAsItIs()
    {
        BuildingGrid grid = _world.Buildings;
        long before = Stamp(grid);

        grid.ForcePlaceStructure(16, 5, StructureKind.WoodWall);
        grid.SetNoRoof(5, -1, noRoof: true);

        Stamp(grid).Should().Be(before);
    }

    private static long Stamp(BuildingGrid grid) => grid.PlanStampOf(0, 0, 15, 15);
}
