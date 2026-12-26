// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Tests.Fakes;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The bench the records of the crafting window are taken over (prompt 268): the shipped recipes, a rich hero and every
/// key said as itself.
/// </summary>
[Collection("GameText")]
public abstract class CraftingRecordTestBase : IDisposable
{
    private readonly ILocalizer _previous = GameText.Current;

    protected CraftingRecordTestBase()
    {
        GameText.Current = new KeyLocalizer();
        this.Stage.Items.Apply(CraftingExplainTests.Catalog("items", "recipes", "enhancement", "repair", "crafting_fees")).Should().BeTrue();
        this.Stage.World.Inner.LocalPlayerGold.Returns(1_000_000L);
        this.Stage.World.Inner.IsReady.Returns(false);
        this.Stage.Hud.PlayerWindow.ActiveTab = PlayerModalTab.Crafting;
    }

    private protected WindowRecordStage Stage { get; } = new();

    private protected CraftingTab Tab => this.Stage.Hud.CraftingTab;

    public void Dispose()
    {
        this.Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Gives the language back and lets go of the stage.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            GameText.Current = _previous;
            this.Stage.Dispose();
        }
    }

    private protected HudPointer Pointer(Vector2 point, int width, int height) =>
        new(this.Stage.World, this.Stage.World, null!, null!, point, width, height);

    private protected static Vector2 RowPoint(in PlayerModalLayout layout, int row)
    {
        RectangleF list = CraftingModalLayout.GetListBounds(in layout);
        return new Vector2(list.X + (list.Width * 0.5f), list.Y + (row * ItemRow.Pitch) + 10f);
    }

    private protected void Press(RectangleF rect, int width, int height)
    {
        Vector2 point = WindowRecordStage.Middle(in rect);
        _ = this.Tab.HandlePointer(this.Pointer(point, width, height));
    }

    // Chooses the recipe by clicking its row, found by its name in the search box.
    private protected void Choose(CraftingRecipe recipe)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(1280, 720);
        this.Stage.Hud.CraftingTab.Search.SetText(this.Stage.Items.GetDisplayName(recipe.Output.ItemId));
        _ = this.Stage.Picture(this.Tab, 1280, 720, null);
        this.Press(new RectangleF(RowPoint(in layout, 0).X, RowPoint(in layout, 0).Y, 1f, 1f), 1280, 720);
        this.Stage.Hud.CraftingTab.Search.Clear();
    }

    private protected CraftingRecipe First(Func<CraftingRecipe, bool> match)
    {
        ReadOnlySpan<CraftingRecipe> all = this.Stage.Items.Rules.Recipes.All;
        for (int i = 0; i < all.Length; i++)
        {
            if (match(all[i]))
            {
                return all[i];
            }
        }

        throw new InvalidOperationException("The shipped recipes hold no such one.");
    }

    private protected void Give(CraftingRecipe recipe)
    {
        Array.Clear(this.Stage.World.Inventory);
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            this.Stage.World.Inventory[i] = new ItemSlot(recipe.Ingredients[i].ItemId, 50);
        }
    }
}
