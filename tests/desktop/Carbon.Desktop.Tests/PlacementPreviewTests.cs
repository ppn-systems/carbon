// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Props;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Characterizes the aim/reach rules that used to sit inline in <c>WorldSceneRenderer.Render</c>.</summary>
public sealed class PlacementPreviewTests : IDisposable
{
    private const float TileSize = 32f;
    private static readonly Vector2 s_player = new(16f, 16f);
    private readonly SubstituteWorldSession _world = new();
    private readonly SyncedItemCatalog _items = new();

    public PlacementPreviewTests()
    {
        _world.Inner.Items.Returns(_items);
        _world.Inner.BuildReachTiles.Returns(4f);
        _world.Inner.SelectedHotbarSlot.Returns((byte)0);
    }

    public void Dispose() => ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void Resolve_NoCursor_AimsAtNothing() =>
        PlacementPreview.Resolve(_world, _world, null, Palette(), s_player, TileSize).Should().Be(PlacementPreview.None);

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void Resolve_BuildToolActive_UsesBuildReachTiles(int tilesAway, bool inReach)
    {
        PlacementPreview aim = PlacementPreview.Resolve(_world, _world, Cursor(tilesAway), Palette(), s_player, TileSize);

        aim.Should().Be(new PlacementPreview(inReach, tilesAway, 0), "the tile is still reported when out of reach");
    }

    [Fact]
    public void Resolve_HeldPlaceable_UsesBuildReach()
    {
        this.Hold(ItemCategory.Placeable);

        PlacementPreview.Resolve(_world, _world, Cursor(3), buildPalette: null, s_player, TileSize).HasTile.Should().BeTrue();
    }

    [Fact]
    public void Resolve_HeldTool_UsesToolReach()
    {
        this.Hold(ItemCategory.Tool);
        int justInside = (int)(ToolReach.Px / TileSize);

        PlacementPreview.Resolve(_world, _world, Cursor(justInside), buildPalette: null, s_player, TileSize).HasTile.Should().BeTrue();
        PlacementPreview.Resolve(_world, _world, Cursor(3), buildPalette: null, s_player, TileSize).HasTile.Should().BeFalse("3 tiles is beyond tool reach but within build reach");
    }

    [Fact]
    public void Resolve_EmptyHandOrOtherItem_AimsAtNothing()
    {
        PlacementPreview.Resolve(_world, _world, Cursor(1), buildPalette: null, s_player, TileSize).Should().Be(PlacementPreview.None);

        this.Hold(ItemCategory.Resource);

        PlacementPreview.Resolve(_world, _world, Cursor(1), buildPalette: null, s_player, TileSize).Should().Be(PlacementPreview.None);
    }

    private static Vector2 Cursor(int tilesAway) => new((tilesAway * TileSize) + 16f, 16f);

    private static BuildPaletteState Palette()
    {
        BuildPaletteState palette = new();
        palette.SelectStructure(StructureKind.WoodWall, StructureCategory.Wall);
        return palette;
    }

    private void Hold(ItemCategory category)
    {
        for (uint id = 1; id < 4096; id++)
        {
            if (_items.Rules.Items.TryGet(id, out ItemArchetype? archetype) && archetype.Category == category)
            {
                _world.Inventory[0] = new ItemSlot(id, 1, 0UL, 1f);
                return;
            }
        }

        Assert.Fail($"no {category} item in the catalog");
    }
}
