// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Maps.C2S;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class BuildPaletteAndDragTests
{
    [Fact]
    public void BuildDragPlanner_LineEmptyAndFilledRectangles_ComputeExpectedTilesWithinCap()
    {
        List<(int X, int Y)> tiles = new(32);

        BuildDragPlanner.CollectTiles(BuildDrawMode.Line, 10, 10, 13, 10, tiles);
        tiles.Should().Equal((10, 10), (11, 10), (12, 10), (13, 10));

        BuildDragPlanner.CollectTiles(BuildDrawMode.EmptyRectangle, 0, 0, 2, 2, tiles);
        tiles.Should().HaveCount(8);
        tiles.Should().NotContain((1, 1));

        BuildDragPlanner.CollectTiles(BuildDrawMode.FilledRectangle, 0, 0, 10, 10, tiles);
        tiles.Should().HaveCount(MapStructurePlaceBatch.MaxTiles);
    }

    [Fact]
    public void BuildPaletteState_RotateAndClose_ManageRotationAndActiveTool()
    {
        BuildPaletteState state = new();
        state.Toggle();
        state.IsOpen.Should().BeTrue();

        state.SelectStructure(StructureType.Workbench, StructureCategory.Station);
        state.ToolMode.Should().Be(BuildToolMode.Place);
        state.DrawMode.Should().Be(BuildDrawMode.SingleTile);
        state.Rotation.Should().Be(StructureRotation.North);

        state.RotateClockwise();
        state.Rotation.Should().Be(StructureRotation.East);
        state.RotateClockwise();
        state.Rotation.Should().Be(StructureRotation.South);

        state.SelectStructure(StructureType.WoodWall, StructureCategory.Wall);
        state.DrawMode.Should().Be(BuildDrawMode.Line);

        state.Close();
        state.IsOpen.Should().BeFalse();
        state.HasActiveTool.Should().BeFalse();
    }
}
