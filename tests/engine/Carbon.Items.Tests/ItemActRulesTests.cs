// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>What a use of the hand is seen as, for the server and the client alike (ADR-135).</summary>
public sealed class ItemActRulesTests
{
    [Theory]
    [InlineData("bread", true, PlayerAct.Eat)]
    [InlineData("mana_tonic", false, PlayerAct.Drink)]
    [InlineData("marrow_cleansing_elixir", false, PlayerAct.Drink)]
    [InlineData("berry_herb", false, PlayerAct.Eat)]
    [InlineData("war_horn", false, PlayerAct.None)]
    [InlineData("home_recall_scroll", false, PlayerAct.None)]
    [InlineData("scroll_whirlwind", false, PlayerAct.None)]
    [InlineData("old_treasure_map", false, PlayerAct.None)]
    [InlineData("firework_tet", false, PlayerAct.None)]
    [InlineData("sapling", false, PlayerAct.Sow)]
    [InlineData("small_charge", false, PlayerAct.Pluck)]
    [InlineData("wood_axe", false, PlayerAct.Swing)]
    public void AShippedItem_IsSeenAs(string code, bool isMeal, PlayerAct expected)
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? entry).Should().BeTrue();
        rules.Items.TryGet(entry!.Id, out ItemArchetype? item).Should().BeTrue();

        ItemActRules.OfHeld(item, entry, isMeal).Should().Be(expected);
    }

    [Fact]
    public void AnEmptyHand_Swings_AndAPlotIsTilledWhereAWallIsHammered()
    {
        ItemActRules.OfHeld(null, null, isMeal: false).Should().Be(PlayerAct.Swing);
        ItemActRules.OfStructure(StructureKind.FarmPlot).Should().Be(PlayerAct.Till);
        ItemActRules.OfStructure(StructureKind.WoodWall).Should().Be(PlayerAct.Hammer);
    }
}
