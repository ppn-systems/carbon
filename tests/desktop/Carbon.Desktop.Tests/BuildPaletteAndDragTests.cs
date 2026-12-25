// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.C2S;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Desktop.Hud.Build;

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

        state.SelectStructure(StructureKind.Workbench, StructureCategory.Station);
        state.ToolMode.Should().Be(BuildToolMode.Place);
        state.DrawMode.Should().Be(BuildDrawMode.SingleTile);
        state.Rotation.Should().Be(StructureRotation.North);

        state.RotateClockwise();
        state.Rotation.Should().Be(StructureRotation.East);
        state.RotateClockwise();
        state.Rotation.Should().Be(StructureRotation.South);

        state.SelectStructure(StructureKind.WoodWall, StructureCategory.Wall);
        state.DrawMode.Should().Be(BuildDrawMode.Line);

        state.Close();
        state.IsOpen.Should().BeFalse();
        state.HasActiveTool.Should().BeFalse();
    }

    [Fact]
    public void BuildPaletteWidget_ComputePanelBounds_DocksEnlargedAtBottomAndClampsNarrowViewports()
    {
        RectangleF standard = BuildPaletteWidget.ComputePanelBounds(1280, 720);
        standard.Width.Should().Be(680f);
        standard.Height.Should().Be(220f);
        standard.X.Should().Be(300f);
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
        StructureCatalog catalog = StructureCatalog.LoadEmbedded();
        world.StructureDefinitions.Returns(catalog);

        RectangleF panel = BuildPaletteWidget.ComputePanelBounds(1280, 720);

        // First structure card in Wall category row
        RectangleF firstCard = BuildPaletteLayout.GetCardRect(in panel, 0);
        Vector2 firstItem = new(firstCard.X + (firstCard.Width * 0.5f), firstCard.Y + (firstCard.Height * 0.5f));
        widget.TryHandleClick(firstItem, world, state, 1280, 720).Should().BeTrue();
        state.ToolMode.Should().Be(BuildToolMode.Place);
        state.SelectedStructure.Should().NotBe(StructureKind.None);

        // Rotate button on bottom-right
        RectangleF rotRect = BuildPaletteLayout.GetRotateRect(in panel);
        Vector2 rotateBtn = new(rotRect.X + (rotRect.Width * 0.5f), rotRect.Y + (rotRect.Height * 0.5f));
        widget.TryHandleClick(rotateBtn, world, state, 1280, 720).Should().BeTrue();
        state.Rotation.Should().Be(StructureRotation.East);

        // Orders tab (7th tab)
        RectangleF ordersRect = BuildPaletteLayout.GetTabRect(in panel, 6);
        Vector2 ordersTab = new(ordersRect.X + (ordersRect.Width * 0.5f), ordersRect.Y + (ordersRect.Height * 0.5f));
        widget.TryHandleClick(ordersTab, world, state, 1280, 720).Should().BeTrue();
        state.IsOrdersTabSelected.Should().BeTrue();
        state.ToolMode.Should().Be(BuildToolMode.None, "the orders tab arms nothing until a tool is chosen");

        // Close button top-right
        RectangleF closeRect = BuildPaletteLayout.GetCloseRect(in panel);
        Vector2 closeBtn = new(closeRect.X + (closeRect.Width * 0.5f), closeRect.Y + (closeRect.Height * 0.5f));
        widget.TryHandleClick(closeBtn, world, state, 1280, 720).Should().BeTrue();
        state.IsOpen.Should().BeFalse();

        // Inspector and card rectangles stay neatly contained inside panel bounds
        RectangleF inspector = BuildPaletteLayout.GetInspectorRect(in panel);
        inspector.Y.Should().BeGreaterThan(firstCard.Bottom);
        inspector.Bottom.Should().BeLessThan(rotRect.Y);
        catalog.TryGet(StructureKind.WoodWall, out StructureDefinition wall).Should().BeTrue();
        wall.Cost.Should().NotBeEmpty();
    }

    [Theory]
    [InlineData(BuildToolMode.Demolish)]
    [InlineData(BuildToolMode.Repair)]
    [InlineData(BuildToolMode.Uninstall)]
    [InlineData(BuildToolMode.NoRoof)]
    public void SelectCategory_PutsAnOrderToolAway(BuildToolMode order)
    {
        BuildPaletteState state = new() { IsOpen = true };
        state.SelectOrderTool(order);

        state.SelectCategory(StructureCategory.Wall);

        state.ToolMode.Should().Be(BuildToolMode.None);
    }

    [Fact]
    public void BuildPaletteWidget_OrdersTab_PutsTheBlueprintAwayAndKeepsAChosenOrder()
    {
        BuildPaletteWidget widget = new();
        BuildPaletteState state = new() { IsOpen = true };
        IWorldReadModel world = Substitute.For<IWorldReadModel>();
        world.StructureDefinitions.Returns(StructureCatalog.LoadEmbedded());
        RectangleF panel = BuildPaletteWidget.ComputePanelBounds(1280, 720);
        RectangleF tab = BuildPaletteLayout.GetTabRect(in panel, 6);
        Vector2 ordersTab = new(tab.X + (tab.Width * 0.5f), tab.Y + (tab.Height * 0.5f));
        state.SelectStructure(StructureKind.WoodWall, StructureCategory.Wall);

        widget.TryHandleClick(ordersTab, world, state, 1280, 720).Should().BeTrue();

        state.HasActiveTool.Should().BeFalse();
        state.SelectOrderTool(BuildToolMode.Repair);
        widget.TryHandleClick(ordersTab, world, state, 1280, 720).Should().BeTrue();
        state.ToolMode.Should().Be(BuildToolMode.Repair);
    }

    [Fact]
    public void BuildPaletteWidget_PageButton_ReachesEveryDecorationPieceAndWrapsAround()
    {
        BuildPaletteWidget widget = new();
        BuildPaletteState state = new() { IsOpen = true };
        state.SelectCategory(StructureCategory.Furniture);
        IWorldReadModel world = Substitute.For<IWorldReadModel>();
        world.StructureDefinitions.Returns(StructureCatalog.LoadEmbedded());
        RectangleF panel = BuildPaletteWidget.ComputePanelBounds(1280, 720);
        RectangleF last = BuildPaletteLayout.GetCardRect(in panel, 7);
        Vector2 pager = new(last.X + (last.Width * 0.5f), last.Y + (last.Height * 0.5f));
        HashSet<StructureKind> reached = [];

        int turns = 0;
        do
        {
            for (int i = 0; i < 7; i++)
            {
                RectangleF card = BuildPaletteLayout.GetCardRect(in panel, i);
                _ = widget.TryHandleClick(new Vector2(card.X + 5f, card.Y + 5f), world, state, 1280, 720);
                _ = reached.Add(state.SelectedStructure);
            }

            widget.TryHandleClick(pager, world, state, 1280, 720).Should().BeTrue();
            turns++;
        }
        while (state.CategoryPage != 0 && turns < 10);

        state.CategoryPage.Should().Be(0);
        reached.Should().Contain([StructureKind.RugSmall, StructureKind.FishTank]);
    }
}
