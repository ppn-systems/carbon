// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A batch of crafts shows what the whole batch takes, not one craft of it.</summary>
public sealed class CraftingBatchCostTests : IDisposable
{
    private readonly SubstituteWorldSession _world = new();

    public void Dispose() => ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void BatchFeeAndNeed_GrowWithTheQuantity()
    {
        SyncedItemCatalog items = new();
        items.Apply(CraftingExplainTests.Catalog("items", "recipes", "enhancement", "repair", "crafting_fees")).Should().BeTrue();
        _world.Inner.Items.Returns(items);
        _world.Inner.LocalPlayerGold.Returns(1_000_000L);
        items.Rules.Recipes.TryGet(1, out CraftingRecipe? recipe).Should().BeTrue();
        items.TryGetCraftingFee(recipe!, out long fee).Should().BeTrue();
        RecipeIngredient ingredient = recipe!.Ingredients[0];
        _world.Inventory[0] = new ItemSlot(ingredient.ItemId, 50);
        CraftingModalWidget widget = new(_world, _world, _world, _world, new ItemCardFactory(_world, _world));
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(1280, 720);
        RectangleF plus = UiStepper.PlusRect(CraftingModalLayout.GetStepperRect(in layout), hasMax: true);
        Vector2 click = new(plus.X + (plus.Width * 0.5f), plus.Y + (plus.Height * 0.5f));

        _ = widget.TryHandleClick(click, 1280, 720, out _, out _);
        _ = widget.TryHandleClick(click, 1280, 720, out _, out _);

        widget.Pane.BatchFee.Should().Be(fee * 3);
        widget.Pane.BatchNeed(in ingredient).Should().Be(ingredient.Quantity * 3);
    }
}
