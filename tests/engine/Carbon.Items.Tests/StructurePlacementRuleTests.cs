// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Structures;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>Who may build without a tool: one rule for the server, the client's requests and the palette.</summary>
public sealed class StructurePlacementRuleTests
{
    private readonly ItemRules _rules = ItemRules.LoadShippedDefaults();

    [Fact]
    public void CanPlaceStructure_EmptyHands_OnlyInCreativeMode()
    {
        ItemSlot[] slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];

        _rules.CanPlaceStructure(slots, 0, StructureKind.WoodWall, 1, isCreative: false).Should().BeFalse();
        _rules.CanPlaceStructure(slots, 0, StructureKind.WoodWall, 1, isCreative: true).Should().BeTrue();
    }

    [Fact]
    public void CanPlaceStructure_AHammer_CoversItsTierOnly()
    {
        ItemSlot[] slots = [new ItemSlot(StarterGameCatalog.WoodHammer, 1)];
        byte tier = _rules.GetBestBuildToolTier(slots);

        _rules.CanPlaceStructure(slots, 0, StructureKind.WoodWall, tier, isCreative: false).Should().BeTrue();
        _rules.CanPlaceStructure(slots, 0, StructureKind.WoodWall, (byte)(tier + 1), isCreative: false).Should().BeFalse();
    }

    [Fact]
    public void CanPlaceStructure_TheKitInTheHand_IsItsOwnTool()
    {
        _rules.ItemCatalog.TryGetByCode("kumquat_tree", out ItemCatalogEntry? entry).Should().BeTrue();
        StructureKind type = (StructureKind)entry!.PlaceableStructureType;
        ItemSlot[] slots = [ItemSlot.Empty, new ItemSlot(entry.Id, 1)];

        _rules.CanPlaceStructure(slots, 1, type, 1, isCreative: false).Should().BeTrue();
        _rules.IsKitInHand(slots, 1, type).Should().BeTrue();
        _rules.IsKitInHand(slots, 0, type).Should().BeFalse("it is not in the hand");
        _rules.IsKitInHand(slots, 1, StructureKind.WoodWall).Should().BeFalse("a kit is a tool for its own piece only");
        _rules.IsKitInHand(slots, 9, type).Should().BeFalse();
    }
}
