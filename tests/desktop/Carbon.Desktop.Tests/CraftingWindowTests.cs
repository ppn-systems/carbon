// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Crafting.Recipes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the crafting list shows first, what its filters leave, when it reorders and where it scrolls to.</summary>
public sealed class CraftingWindowTests : IDisposable
{
    private readonly SubstituteWorldSession _world = new();
    private readonly SyncedItemCatalog _items = new();
    private readonly CraftRecipePane _pane;
    private readonly RecipeBrowser _browser;

    public CraftingWindowTests()
    {
        _items.Apply(CraftingExplainTests.Catalog("items", "recipes", "enhancement", "repair", "crafting_fees")).Should().BeTrue();
        _world.Inner.Items.Returns(_items);
        _world.Inner.LocalPlayerGold.Returns(1_000_000L);
        _pane = new CraftRecipePane(_world);
        _browser = new RecipeBrowser(_pane, new CraftPlanner(_world, _world, _world, _world), new TextFieldBuffer(maxLength: 32), _world);
    }

    public void Dispose() => ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Theory]
    [InlineData(CraftingStation.Forge)]
    [InlineData(CraftingStation.Workbench)]
    [InlineData(CraftingStation.Stove)]
    [InlineData(CraftingStation.Alchemy)]
    public void ShowStation_ListsItsRecipesAloneAndEveryRecipeAgain(CraftingStation station)
    {
        this.Open();
        int everything = _browser.List.Count;

        _browser.ShowStation(station);
        this.Open();

        _browser.List.Count.Should().Be(RecipeBrowser.Total(_items.Rules, station)).And.BePositive().And.BeLessThan(everything);
        for (int row = 0; row < _browser.List.Count; row++)
        {
            this.Listed(row).Station.Should().Be(station);
        }

        _browser.ShowStation(null);
        this.Open();
        _browser.List.Count.Should().Be(everything);
    }

    [Fact]
    public void Open_WithMaterialsForOneRecipe_PutsItFirstAndShowsIt()
    {
        CraftingRecipe recipe = this.HandRecipeBelowTheFirstPage();
        this.Give(recipe);

        this.Open();

        this.Listed(0).Id.Should().Be(recipe.Id);
        _pane.RecipeId.Should().Be((ushort)recipe.Id);
    }

    [Fact]
    public void OpenList_WhenMaterialsChange_KeepsItsOrder()
    {
        this.Open();
        uint[] before = this.Order();

        this.Give(this.HandRecipeBelowTheFirstPage());
        this.Draw();

        this.Order().Should().Equal(before, "a row never moves under the pointer");
    }

    [Fact]
    public void ChangingAFilter_StartsTheNewListAtTheTop()
    {
        this.Open();
        _ = _browser.List.Range.Step(5);
        _browser.List.Range.First.Should().Be(5);

        _browser.Show(CraftingCategory.Weapons);
        this.Draw();

        _browser.List.Range.First.Should().Be(0);
    }

    [Fact]
    public void Select_ARecipeBelowTheFirstPage_ScrollsToItsRow()
    {
        this.Open();
        CraftingRecipe last = this.Listed(_browser.List.Count - 1);

        _browser.Select((ushort)last.Id);
        this.Draw();

        int row = _browser.List.RowOf(_items.Rules.Recipes.All.IndexOf(last));
        row.Should().BeInRange(_browser.List.Range.First, _browser.List.Range.First + CraftingModalLayout.VisibleRows - 1);
    }

    [Theory]
    [InlineData((byte)CraftingCategory.Weapons, ItemCategory.Weapon)]
    [InlineData((byte)CraftingCategory.Armor, ItemCategory.Armor)]
    [InlineData((byte)CraftingCategory.Potions, ItemCategory.Consumable)]
    public void Category_ListsOnlyItsOwnKindOfOutput(byte category, ItemCategory kind)
    {
        this.Open();

        _browser.Show((CraftingCategory)category);
        this.Draw();

        _browser.List.Count.Should().BeGreaterThan(0);
        for (int row = 0; row < _browser.List.Count; row++)
        {
            _items.Rules.Items.TryGet(this.Listed(row).Output.ItemId, out ItemArchetype? def).Should().BeTrue();
            def!.Category.Should().Be(kind);
        }
    }

    [Fact]
    public void ReadyOnly_ListsWhatCanBeMadeFromTheBag_AndTheSearchNarrowsByName()
    {
        CraftingRecipe recipe = this.HandRecipeBelowTheFirstPage();
        this.Give(recipe);
        this.Open();

        _browser.ToggleReadyOnly();
        this.Draw();

        this.Order().Should().Contain(recipe.Id);
        for (int row = 0; row < _browser.List.Count; row++)
        {
            CraftStock.CanCraft(_world, _world.Inventory, this.Listed(row)).Should().BeTrue();
        }

        _browser.ToggleReadyOnly();
        _browser.SearchInput.SetText(_items.GetDisplayName(recipe.Output.ItemId));
        this.Draw();

        this.Order().Should().Contain(recipe.Id);
        _browser.List.Count.Should().BeLessThan(RecipeBrowser.Total(_items.Rules));
    }

    [Fact]
    public void Total_CountsEveryRecipeButTheFurnaceOnes()
    {
        this.Open();

        int furnace = 0;
        foreach (CraftingRecipe recipe in _items.Rules.Recipes.All)
        {
            furnace += recipe.Station == CraftingStation.Furnace ? 1 : 0;
        }

        furnace.Should().BeGreaterThan(0);
        RecipeBrowser.Total(_items.Rules).Should().Be(_items.Rules.Recipes.All.Length - furnace).And.Be(_browser.List.Count);
    }

    [Fact]
    public void AFilterThatHidesTheChosenRecipe_ShowsTheFirstOneLeftInItsStead()
    {
        CraftingRecipe hand = this.HandRecipeBelowTheFirstPage();
        this.Open();
        _browser.Select((ushort)hand.Id);
        this.Draw();

        _browser.SearchInput.SetText(_items.GetDisplayName(this.Listed(0).Output.ItemId));
        this.Draw();

        _browser.List.Count.Should().BeGreaterThan(0);
        this.Order().Should().NotContain(hand.Id);
        _pane.RecipeId.Should().Be((ushort)this.Listed(0).Id);
    }

    [Fact]
    public void SelectRecipeOf_AnIngredient_ClearsTheFiltersAndScrollsToItsRecipe()
    {
        CraftingRecipe made = this.MadeIngredient();
        this.Open();
        _browser.Show(CraftingCategory.Potions);
        _browser.ToggleReadyOnly();
        _browser.SearchInput.SetText("nothing is called this");
        this.Draw();

        _browser.SelectRecipeOf(made.Output.ItemId);

        _browser.Category.Should().Be(CraftingCategory.All);
        _browser.ReadyOnly.Should().BeFalse();
        _browser.SearchInput.Text.Should().BeEmpty();
        _pane.RecipeId.Should().Be((ushort)made.Id);
        int row = _browser.List.RowOf(_items.Rules.Recipes.All.IndexOf(made));
        row.Should().BeInRange(_browser.List.Range.First, _browser.List.Range.First + CraftingModalLayout.VisibleRows - 1);
    }

    [Fact]
    public void SelectRecipeOf_WhatOnlyAFurnaceMakes_ChangesNothing()
    {
        uint smelted = this.FurnaceOnlyOutput();
        this.Open();
        _browser.Show(CraftingCategory.Weapons);
        this.Draw();
        ushort chosen = _pane.RecipeId;

        _browser.SelectRecipeOf(smelted);

        _browser.Category.Should().Be(CraftingCategory.Weapons);
        _pane.RecipeId.Should().Be(chosen);
    }

    private void Open()
    {
        _browser.Open();
        this.Draw();
    }

    // What every pass of a frame does first.
    private void Draw() => _browser.Refresh();

    private CraftingRecipe Listed(int row) => _items.Rules.Recipes.All[_browser.List[row]];

    private uint[] Order()
    {
        List<uint> ids = [];
        for (int i = 0; i < _browser.List.Count; i++)
        {
            ids.Add(this.Listed(i).Id);
        }

        return [.. ids];
    }

    // A recipe crafted by hand that stands far down the list while nothing is in the bag.
    private CraftingRecipe HandRecipeBelowTheFirstPage()
    {
        ReadOnlySpan<CraftingRecipe> all = _items.Rules.Recipes.All;
        for (int i = all.Length - 1; i >= 0; i--)
        {
            if (all[i].Station == CraftingStation.None)
            {
                return all[i];
            }
        }

        throw new InvalidOperationException("The shipped recipes hold none crafted by hand.");
    }

    // The first recipe, made here, of something another recipe takes.
    private CraftingRecipe MadeIngredient()
    {
        foreach (CraftingRecipe parent in _items.Rules.Recipes.All)
        {
            foreach (CraftingRecipe child in _items.Rules.Recipes.All)
            {
                if (child.Station != CraftingStation.Furnace && child.Output.ItemId == parent.Ingredients[0].ItemId)
                {
                    return child;
                }
            }
        }

        throw new InvalidOperationException("The shipped recipes hold no ingredient that is crafted.");
    }

    private uint FurnaceOnlyOutput()
    {
        foreach (CraftingRecipe smelted in _items.Rules.Recipes.All)
        {
            bool elsewhere = false;
            foreach (CraftingRecipe other in _items.Rules.Recipes.All)
            {
                elsewhere |= other.Output.ItemId == smelted.Output.ItemId && other.Station != CraftingStation.Furnace;
            }

            if (smelted.Station == CraftingStation.Furnace && !elsewhere)
            {
                return smelted.Output.ItemId;
            }
        }

        throw new InvalidOperationException("The shipped recipes hold nothing only a furnace makes.");
    }

    private void Give(CraftingRecipe recipe)
    {
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            _world.Inventory[i] = new ItemSlot(recipe.Ingredients[i].ItemId, 500);
        }
    }
}
