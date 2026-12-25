// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the crafting list shows first, when it reorders and where it scrolls to.</summary>
public sealed class CraftingWindowTests : IDisposable
{
    private readonly SubstituteWorldSession _world = new();
    private readonly SyncedItemCatalog _items = new();
    private readonly CraftingModalWidget _widget = new();

    public CraftingWindowTests()
    {
        _items.Apply(CraftingExplainTests.Catalog("items", "recipes", "enhancement", "repair", "crafting_fees")).Should().BeTrue();
        _world.Inner.Items.Returns(_items);
        _world.Inner.LocalPlayerGold.Returns(1_000_000L);
    }

    public void Dispose() => ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void Open_WithMaterialsForOneRecipe_PutsItFirstAndShowsIt()
    {
        CraftingRecipe recipe = this.HandRecipeBelowTheFirstPage();
        this.Give(recipe);

        this.Open();

        this.Listed(0).Id.Should().Be(recipe.Id);
        _widget.SelectedRecipeId.Should().Be((ushort)recipe.Id);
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
        _widget.Scroll(5);
        _widget.List.Range.First.Should().Be(5);

        this.Click(CraftingModalLayout.GetFilterTabRect(this.Layout, 1));

        _widget.List.Range.First.Should().Be(0);
    }

    [Fact]
    public void Select_ARecipeBelowTheFirstPage_ScrollsToItsRow()
    {
        this.Open();
        CraftingRecipe last = this.Listed(_widget.List.Count - 1);

        _widget.Select((ushort)last.Id);
        this.Draw();

        int row = _widget.List.RowOf(_items.Rules.Recipes.All.IndexOf(last));
        row.Should().BeInRange(_widget.List.Range.First, _widget.List.Range.First + CraftingModalLayout.VisibleRows - 1);
    }

    private PlayerModalLayout Layout => PlayerModalTabs.ComputeCraftingLayout(1280, 720);

    private void Open()
    {
        _widget.Open();
        this.Draw();
    }

    // A click on the empty header rebuilds the list exactly as a frame does.
    private void Draw() => this.Click(new Carbon.Graphics.Batching.Common.RectangleF(this.Layout.ContentX, this.Layout.Oy, 1f, 1f));

    private void Click(Carbon.Graphics.Batching.Common.RectangleF rect)
    {
        Vector2 point = CraftingModalLayout.Center(in rect);
        _ = _widget.TryHandleClick(point, _world, 1280, 720, out _, out _);
    }

    private CraftingRecipe Listed(int row) => _items.Rules.Recipes.All[_widget.List[row]];

    private uint[] Order()
    {
        List<uint> ids = [];
        for (int i = 0; i < _widget.List.Count; i++)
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

    private void Give(CraftingRecipe recipe)
    {
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            _world.Inventory[i] = new ItemSlot(recipe.Ingredients[i].ItemId, 500);
        }
    }
}
