// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Building.C2S;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Build;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls;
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
        tiles.Should().HaveCount(PlaceStructureBatch.MaxTiles);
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
        standard.Height.Should().Be(228f);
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
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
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
        RectangleF ordersRect = UiTabStrip.TabRect(BuildPaletteLayout.GetTabsRect(in panel), 6, BuildCategoryTabs.Count);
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
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.StructureDefinitions.Returns(StructureCatalog.LoadEmbedded());
        RectangleF panel = BuildPaletteWidget.ComputePanelBounds(1280, 720);
        RectangleF tab = UiTabStrip.TabRect(BuildPaletteLayout.GetTabsRect(in panel), 6, BuildCategoryTabs.Count);
        Vector2 ordersTab = new(tab.X + (tab.Width * 0.5f), tab.Y + (tab.Height * 0.5f));
        state.SelectStructure(StructureKind.WoodWall, StructureCategory.Wall);

        widget.TryHandleClick(ordersTab, world, state, 1280, 720).Should().BeTrue();

        state.HasActiveTool.Should().BeFalse();
        state.SelectOrderTool(BuildToolMode.Repair);
        widget.TryHandleClick(ordersTab, world, state, 1280, 720).Should().BeTrue();
        state.ToolMode.Should().Be(BuildToolMode.Repair);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BuildPaletteWidget_PagerAndWheel_ReachEveryPieceOfTheLongestCategoryBothWays(bool wheel)
    {
        BuildPaletteWidget widget = new();
        BuildPaletteState state = new() { IsOpen = true };
        StructureCatalog catalog = StructureCatalog.LoadEmbedded();
        state.SelectCategory(StructureCategory.Furniture);
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.StructureDefinitions.Returns(catalog);
        RectangleF panel = BuildPaletteWidget.ComputePanelBounds(1280, 720);
        RectangleF pager = BuildPaletteLayout.GetPagerRect(in panel);
        StructureKind[] every = [.. catalog.Definitions.Where(d => d.Buildable && d.Category == StructureCategory.Furniture).Select(d => d.Type)];
        every.Length.Should().BeGreaterThan(8, "the longest category has pages");

        foreach (int direction in new[] { 1, -1 })
        {
            HashSet<StructureKind> reached = [];
            int pages = 0;
            int page;
            do
            {
                page = state.CategoryPage;
                for (int i = 0; i < BuildPaletteLayout.CardsPerPage(in panel); i++)
                {
                    RectangleF card = BuildPaletteLayout.GetCardRect(in panel, i);
                    _ = widget.TryHandleClick(new Vector2(card.X + 5f, card.Y + 5f), world, state, 1280, 720);
                    _ = reached.Add(state.SelectedStructure);
                }

                if (wheel)
                {
                    widget.TryHandleWheel(new Vector2(panel.X + 40f, panel.Y + 80f), direction, world, state, 1280, 720).Should().BeTrue();
                }
                else
                {
                    RectangleF arrow = direction > 0 ? UiPager.NextRect(in pager) : UiPager.PreviousRect(in pager);
                    _ = widget.TryHandleClick(new Vector2(arrow.X + 2f, arrow.Y + 2f), world, state, 1280, 720);
                }

                pages++;
            }
            while (state.CategoryPage != page && pages < 10);

            reached.Should().Contain(every, "direction {0}", direction);
            pages.Should().BeGreaterThan(1);
        }
    }
}
