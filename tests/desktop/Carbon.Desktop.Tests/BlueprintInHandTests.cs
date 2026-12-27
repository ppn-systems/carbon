// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Which structure the player is about to place, and what the bag holds of a material.</summary>
public sealed class BlueprintInHandTests : IDisposable
{
    private readonly SubstituteWorldSession _world = new();
    private readonly SyncedItemCatalog _items = new();

    public BlueprintInHandTests()
    {
        _world.Inner.Items.Returns(_items);
        _world.Inner.SelectedHotbarSlot.Returns((byte)0);
    }

    public void Dispose() => ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void TryResolve_StructureChosenInThePalette_WinsOverTheHeldKit()
    {
        _ = this.HoldKit();
        BuildPaletteState palette = new();
        palette.SelectStructure(StructureKind.StoneWall, StructureCategory.Wall);

        BlueprintInHand.TryResolve(_world, palette, out StructureKind type).Should().BeTrue();

        type.Should().Be(StructureKind.StoneWall);
    }

    [Fact]
    public void TryResolve_PaletteNotPlacing_TakesTheHeldKit()
    {
        StructureKind kit = this.HoldKit();
        BuildPaletteState palette = new();
        palette.SelectStructure(StructureKind.StoneWall, StructureCategory.Wall);
        palette.ClearTool();

        BlueprintInHand.TryResolve(_world, palette, out StructureKind type).Should().BeTrue();

        type.Should().Be(kit);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TryResolve_EmptyHandOrOtherItem_HasNothingToPlace(bool holdsSomethingElse)
    {
        if (holdsSomethingElse)
        {
            _world.Inventory[0] = new ItemSlot(this.Find(item => item.Category == ItemCategory.Resource).Id, 1, 0UL, 1f);
        }

        BlueprintInHand.TryResolve(_world, palette: null, out StructureKind type).Should().BeFalse();

        type.Should().Be(StructureKind.None);
    }

    [Fact]
    public void CountInBag_StacksOfOneCode_AreAddedUpAndOthersLeftOut()
    {
        _items.Rules.ItemCatalog.TryGetByCode("wood_log", out ItemCatalogEntry? wood).Should().BeTrue();
        _items.Rules.ItemCatalog.TryGetByCode("stone_chunk", out ItemCatalogEntry? stone).Should().BeTrue();
        _world.Inventory[1] = new ItemSlot(wood!.Id, 7, 0UL, 1f);
        _world.Inventory[2] = new ItemSlot(stone!.Id, 4, 0UL, 1f);
        _world.Inventory[PlayerInventoryLayout.HotbarCount] = new ItemSlot(wood.Id, 5, 0UL, 1f);

        BlueprintInHand.CountInBag(_world, "wood_log").Should().Be(12);
        BlueprintInHand.CountInBag(_world, "no_such_item").Should().Be(0);
    }

    private StructureKind HoldKit()
    {
        ItemArchetype kit = this.Find(item => item.Category == ItemCategory.Placeable && item.PlaceableStructureType != 0);
        _world.Inventory[0] = new ItemSlot(kit.Id, 1, 0UL, 1f);
        return (StructureKind)kit.PlaceableStructureType;
    }

    private ItemArchetype Find(Predicate<ItemArchetype> wanted)
    {
        for (uint id = 1; id < 4096; id++)
        {
            if (_items.Rules.Items.TryGet(id, out ItemArchetype? archetype) && wanted(archetype))
            {
                return archetype;
            }
        }

        throw new InvalidOperationException("the catalog holds no such item");
    }
}
