// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>
/// The rows of the recipe list and its scroll bar: what a row says and which one is under the pointer.
/// </summary>
internal sealed class RecipeRows
{
    private readonly RecipeBrowser _browser;
    private readonly CraftRecipePane _pane;
    private readonly CraftPlanner _planner;
    private readonly CraftRowNotes _notes = new();
    private readonly CachedText[] _names = CachedText.CreateArray(VisibleRows);
    private readonly UiScrollBar _scrollBar = new();
    private readonly Func<uint, int> _stored;
    private IWorldReadModel? _world;

    public RecipeRows(RecipeBrowser browser, CraftRecipePane pane, CraftPlanner planner)
    {
        _browser = browser;
        _pane = pane;
        _planner = planner;
        _stored = id => _world!.CountInStorage(id);
    }

    /// <summary>Lets go of a held scroll bar.</summary>
    public void Release() => _scrollBar.Release();

    /// <summary>Takes a click on the scroll bar or a row; returns whether it was on one.</summary>
    public bool Click(Vector2 mouse, in PlayerModalLayout layout, IWorldInventoryView world)
    {
        if (_scrollBar.HandlePointer(GetScrollTrackRect(in layout), _browser.List.Range, mouse, pressed: true, down: true))
        {
            return true;
        }

        if (!this.Rows(in layout).TryHit(mouse, out int row))
        {
            return false;
        }

        _browser.Choose(world.Items.Rules, row);
        return true;
    }

    /// <summary>Follows a held scroll bar.</summary>
    public void Drag(Vector2 mouse, in PlayerModalLayout layout)
    {
        if (_scrollBar.IsDragging)
        {
            _ = _scrollBar.HandlePointer(GetScrollTrackRect(in layout), _browser.List.Range, mouse, pressed: false, down: true);
        }
    }

    public void CollectFocus(HudFocusTargets targets, in PlayerModalLayout layout, IWorldInventoryView world)
    {
        foreach (ShownRecipe row in this.Shown(in layout, world))
        {
            targets.Add(row.Rect);
        }

        ScrollBarFocus.AddPages(targets, GetScrollTrackRect(in layout), _browser.List.Range);
    }

    public void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldInventoryView world, in PlayerModalLayout layout, Vector2? mouse, bool pointerDown)
    {
        UiSurface.DrawCard(spriteBatch, skin, GetListCardRect(in layout));
        foreach (ShownRecipe row in this.Shown(in layout, world))
        {
            RectangleF rect = row.Rect;
            ItemRow.Draw(
                spriteBatch,
                skin,
                in rect,
                ItemCellState.OfStack(world.Items.Rules, row.Recipe.Output.ItemId, row.Recipe.Output.Quantity),
                mouse is { } point && rect.Contains(point),
                row.Recipe.Id == _pane.RecipeId);
            if (this.ShowsIngredients(world, in row))
            {
                RecipeRowIngredients.DrawSkin(spriteBatch, skin, in rect, row.Recipe);
            }

            if (_pane.Marks.IsPinned(row.Recipe.Id))
            {
                UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Star, new Vector2(rect.Right - 9f, rect.Y + 11f), UiPalette.TextWarm);
            }
        }

        _scrollBar.Draw(spriteBatch, skin, GetScrollTrackRect(in layout), _browser.List.Range, mouse, pointerDown);
    }

    public void DrawIcons(
        GeometryBatch batch, IVectorArtLibrary? art, IWorldInventoryView world, in PlayerModalLayout layout, float time, GraphicsQuality quality)
    {
        foreach (ShownRecipe row in this.Shown(in layout, world))
        {
            ItemRow.DrawIcon(batch, art, row.Rect, ItemCellState.OfStack(world.Items.Rules, row.Recipe.Output.ItemId), time, quality);
            if (this.ShowsIngredients(world, in row))
            {
                RecipeRowIngredients.Draw(batch, art, world, _browser.Bag, row.Rect, row.Recipe, time, quality);
            }
        }
    }

    /// <summary>Writes the recipe cells' numbers, which have a font of their own, before the window's words.</summary>
    public void DrawCellText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, IWorldInventoryView world, in PlayerModalLayout layout)
    {
        foreach (ShownRecipe row in this.Shown(in layout, world))
        {
            ItemCell.DrawText(
                spriteBatch, skin, fonts, ItemRow.CellRect(row.Rect), ItemCellState.OfStack(world.Items.Rules, row.Recipe.Output.ItemId));
        }
    }

    /// <summary>Writes the rows' names and second lines, or that nothing passes the filters.</summary>
    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, IWorldReadModel world, in PlayerModalLayout layout)
    {
        _world = world;
        ReadOnlySpan<ItemSlot> bag = _browser.Bag;
        foreach (ShownRecipe row in this.Shown(in layout, world))
        {
            CraftingRecipe recipe = row.Recipe;
            CraftOutlook outlook = _planner.Outlook(world, bag, recipe);
            string name = world.Items.GetDisplayName(recipe.Output.ItemId);
            string label = recipe.Output.Quantity > 1
                ? _names[row.Shown].Format("craft.output", new TextArg("item", name), new TextArg("count", recipe.Output.Quantity))
                : name;
            ItemRow.DrawText(
                spriteBatch,
                skin,
                fonts,
                row.Rect,
                ItemCellState.OfStack(world.Items.Rules, recipe.Output.ItemId),
                label,
                _notes.Get(row.Shown, world.Items, recipe, outlook.Plan, bag, _stored),
                right: 14f,
                cellText: false,
                secondRight: this.ShowsIngredients(world, in row) ? RecipeRowIngredients.Room(recipe) : 0f);
        }

        if (_browser.List.Count == 0)
        {
            RectangleF card = GetListCardRect(in layout);
            UiText.DrawCenteredTruncatedText(
                spriteBatch, fonts.Ui, GameText.Get("craft.no_recipes"), in card, card.Width - UiMetrics.Space4,
                UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
        }
    }

    /// <summary>Gets what the recipe of the row under <paramref name="mouse"/> makes, and where the row is.</summary>
    public bool TryGetHovered(
        Vector2 mouse, in PlayerModalLayout layout, ItemRules rules, out uint itemId, out int quantity, out RectangleF anchor)
    {
        itemId = 0;
        quantity = 0;
        UiRowList rows = this.Rows(in layout);
        if (!rows.TryHit(mouse, out int row) || !rows.TryGetRect(row, out anchor))
        {
            anchor = default;
            return false;
        }

        CraftingRecipe recipe = rules.Recipes.All[_browser.List[row]];
        (itemId, quantity) = (recipe.Output.ItemId, recipe.Output.Quantity);
        return true;
    }

    // Two recipes that make one thing read alike: their rows show what each of them takes.
    private bool ShowsIngredients(IWorldInventoryView world, in ShownRecipe row) =>
        _browser.List.SharesOutput(world.Items.Rules.Recipes.All, _browser.List.Range.First + row.Shown);

    private UiRowList Rows(in PlayerModalLayout layout) => new(GetListBounds(in layout), ItemRow.Height, ItemRow.Pitch, _browser.List.Range);

    private ShownRecipes Shown(in PlayerModalLayout layout, IWorldInventoryView world) =>
        new(this.Rows(in layout), _browser.List, world.Items.Rules.Recipes.All);
}
