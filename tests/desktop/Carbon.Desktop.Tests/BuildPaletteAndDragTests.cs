// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.C2S;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Rendering.Hud;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using NSubstitute;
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

    [Fact]
    public void BuildPaletteWidget_ComputePanelBounds_DocksEnlargedAtBottomAndClampsNarrowViewports()
    {
        RectangleF standard = BuildPaletteWidget.ComputePanelBounds(1280, 720);
        standard.Width.Should().Be(660f);
        standard.Height.Should().Be(166f);
        standard.X.Should().Be(310f);
        standard.Bottom.Should().Be(720f - 14f);

        RectangleF narrow = BuildPaletteWidget.ComputePanelBounds(500, 720);
        narrow.Width.Should().Be(476f);
        narrow.X.Should().Be(12f);
    }

    [Fact]
    public void BuildPaletteWidget_TryHandleClick_SelectsTabStructureModeRotateAndClose()
    {
        BuildPaletteWidget widget = new();
        BuildPaletteState state = new() { IsOpen = true };
        IWorldReadModel world = Substitute.For<IWorldReadModel>();
        world.StructureDefinitions.Returns(StructureCatalog.LoadEmbedded());

        RectangleF panel = BuildPaletteWidget.ComputePanelBounds(1280, 720);

        // First structure slot in Wall category row
        Vector2 firstItem = new(panel.X + 20f, panel.Y + 60f);
        widget.TryHandleClick(firstItem, world, state, 1280, 720).Should().BeTrue();
        state.ToolMode.Should().Be(BuildToolMode.Place);
        state.SelectedStructure.Should().NotBe(StructureType.None);

        // Rotate button on bottom-right
        Vector2 rotateBtn = new(panel.X + panel.Width - 60f, panel.Y + panel.Height - 22f);
        widget.TryHandleClick(rotateBtn, world, state, 1280, 720).Should().BeTrue();
        state.Rotation.Should().Be(StructureRotation.East);

        // Orders tab (7th tab)
        float tabsAvail = panel.Width - 26f - 24f;
        float tabW = (tabsAvail - (6f * 5f)) / 7f;
        Vector2 ordersTab = new(panel.X + 10f + (6f * (tabW + 5f)) + (tabW * 0.5f), panel.Y + 20f);
        widget.TryHandleClick(ordersTab, world, state, 1280, 720).Should().BeTrue();
        state.IsOrdersTabSelected.Should().BeTrue();
        state.ToolMode.Should().Be(BuildToolMode.Demolish);

        // Close button top-right
        Vector2 closeBtn = new(panel.X + panel.Width - 18f, panel.Y + 18f);
        widget.TryHandleClick(closeBtn, world, state, 1280, 720).Should().BeTrue();
        state.IsOpen.Should().BeFalse();
    }
}
