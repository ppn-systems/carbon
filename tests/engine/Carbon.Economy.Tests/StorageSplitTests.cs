// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Vendor;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Enchanting;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>What the bag and what storage pay for one craft (ADR-123).</summary>
public sealed class StorageSplitTests
{
    private static readonly CraftingRecipe s_recipe = new(1, [new(1, 3), new(1, 2)], new ItemSlot(2, 1));

    [Theory]
    [InlineData(5, 0, 0, 0)]
    [InlineData(4, 1, 0, 1)]
    [InlineData(1, 4, 2, 2)]
    [InlineData(0, 5, 3, 2)]
    public void TheBagPaysFirst_AlsoForAnItemListedTwice(int inBag, int inStorage, int first, int second)
    {
        ItemSlot[] bag = [new ItemSlot(1, inBag)];
        int[] missing = new int[2];

        CraftingRecipe fromBag = StorageSplit.ForBag(s_recipe, bag, [inStorage, inStorage], missing);

        missing.Should().Equal(first, second);
        fromBag.Ingredients[0].Quantity.Should().Be(3 - first);
        fromBag.Ingredients[1].Quantity.Should().Be(2 - second);
    }

    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(1, 2, true)]
    [InlineData(3, 0, true)]
    public void Covers_AddsStorageToTheBag(int inBag, int inStorage, bool covered)
    {
        CraftingRecipe recipe = new(1, [new(1, 3)], new ItemSlot(2, 1));

        StorageSplit.Covers(recipe, [new ItemSlot(1, inBag)], [inStorage]).Should().Be(covered);
    }

    [Fact]
    public void AnEnchantedPieceInTheBag_IsNotPartOfTheBagsShare()
    {
        CraftingRecipe recipe = new(1, [new(1, 1)], new ItemSlot(2, 1));
        ItemSlot[] bag = [new ItemSlot(1, 1, Enchantments: new ItemEnchantments(0x0101UL, 1))];
        int[] missing = new int[1];

        StorageSplit.Covers(recipe, bag, [0]).Should().BeFalse();
        CraftingRecipe fromBag = StorageSplit.ForBag(recipe, bag, [1], missing);

        missing.Should().Equal(1);
        fromBag.Ingredients[0].Quantity.Should().Be(0);
    }

    [Theory]
    [InlineData(StructureKind.Workbench, CraftingStation.Workbench)]
    [InlineData(StructureKind.ForgeAnvil, CraftingStation.Forge)]
    [InlineData(StructureKind.Stove, CraftingStation.Stove)]
    [InlineData(StructureKind.Campfire, CraftingStation.Stove)]
    [InlineData(StructureKind.CookingPot, CraftingStation.Stove)]
    [InlineData(StructureKind.AlchemyBench, CraftingStation.Alchemy)]
    [InlineData(StructureKind.WoodChest, CraftingStation.None)]
    public void StationOf_NamesTheStationAStructureServes(StructureKind kind, CraftingStation station) =>
        CraftingVenueRule.StationOf(kind).Should().Be(station);

    [Fact]
    public void ShortTogether_TheRecipeIsLeftWhole()
    {
        ItemSlot[] bag = [new ItemSlot(1, 2)];

        StorageSplit.ForBag(s_recipe, bag, [2, 2], new int[2]).Should().BeSameAs(s_recipe);
    }
}
