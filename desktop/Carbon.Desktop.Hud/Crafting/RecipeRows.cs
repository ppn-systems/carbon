// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The rows of the recipe list and its scroll bar: what a row says, which one is under the pointer, and the card of the
/// hovered row or of the chosen recipe's items.
/// </summary>
internal sealed class RecipeRows
{
    private readonly RecipeBrowser _browser;
    private readonly CraftRecipePane _pane;
    private readonly CraftPlanner _planner;
    private readonly CraftRowNotes _notes = new();
    private readonly CachedText[] _names = CachedText.CreateArray(VisibleRows);
    private readonly ItemCardPopup _card = new();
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
    public bool Click(Vector2 mouse, in PlayerModalLayout layout, IWorldReadModel world)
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

    public void CollectFocus(HudFocusTargets targets, in PlayerModalLayout layout, IWorldReadModel world)
    {
        foreach (ShownRecipe row in this.Shown(in layout, world))
        {
            targets.Add(row.Rect);
        }

        ScrollBarFocus.AddPages(targets, GetScrollTrackRect(in layout), _browser.List.Range);
    }

    public void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldReadModel world, in PlayerModalLayout layout, Vector2? mouse, bool pointerDown)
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
            if (_pane.Marks.IsPinned(row.Recipe.Id))
            {
                UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Star, new Vector2(rect.Right - 9f, rect.Y + 11f), UiPalette.TextWarm);
            }
        }

        _scrollBar.Draw(spriteBatch, skin, GetScrollTrackRect(in layout), _browser.List.Range, mouse, pointerDown);
    }

    public void DrawIcons(
        GeometryBatch batch, IVectorArtLibrary? art, IWorldReadModel world, in PlayerModalLayout layout, float time, GraphicsQuality quality)
    {
        foreach (ShownRecipe row in this.Shown(in layout, world))
        {
            ItemRow.DrawIcon(batch, art, row.Rect, ItemCellState.OfStack(world.Items.Rules, row.Recipe.Output.ItemId), time, quality);
        }
    }

    /// <summary>Writes the recipe cells' numbers, which have a font of their own, before the window's words.</summary>
    public void DrawCellText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, IWorldReadModel world, in PlayerModalLayout layout)
    {
        foreach (ShownRecipe row in this.Shown(in layout, world))
        {
            ItemCell.DrawText(spriteBatch, skin, fonts, ItemRow.CellRect(row.Rect), ItemCellState.OfStack(world.Items.Rules, row.Recipe.Output.ItemId));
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
                cellText: false);
        }

        if (_browser.List.Count == 0)
        {
            RectangleF card = GetListCardRect(in layout);
            NineSliceUiSkin.DrawCenteredTruncatedText(
                spriteBatch, fonts.Ui, GameText.Get("craft.no_recipes"), in card, card.Width - UiMetrics.Space4, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
        }
    }

    /// <summary>Draws the card under <paramref name="mouse"/> on top of the window.</summary>
    public void DrawCard(in HudWindowFrame frame, in PlayerModalLayout layout, Vector2 mouse)
    {
        IWorldReadModel world = frame.World;
        uint itemId;
        int quantity;
        UiRowList rows = this.Rows(in layout);
        if (rows.TryHit(mouse, out int row) && rows.TryGetRect(row, out RectangleF anchor))
        {
            CraftingRecipe recipe = world.Items.Rules.Recipes.All[_browser.List[row]];
            (itemId, quantity) = (recipe.Output.ItemId, recipe.Output.Quantity);
        }
        else if (!_browser.TryGetChosen(world.Items.Rules, out CraftingRecipe? chosen) ||
                 !_pane.TryGetHovered(mouse, in layout, chosen, out itemId, out quantity, out anchor))
        {
            _card.Hide();
            return;
        }

        ItemRules rules = world.Items.Rules;
        float durability = rules.Items.TryGet(itemId, out ItemArchetype? def) ? def.MaxDurability : 0f;
        ItemSlot output = new(itemId, quantity, Durability: durability);
        _card.Render(in frame, in output, in anchor);
    }

    /// <summary>Forgets the card, when nothing is hovered.</summary>
    public void HideCard() => _card.Hide();

    private UiRowList Rows(in PlayerModalLayout layout) => new(GetListBounds(in layout), ItemRow.Height, ItemRow.Pitch, _browser.List.Range);

    private ShownRecipes Shown(in PlayerModalLayout layout, IWorldReadModel world) =>
        new(this.Rows(in layout), _browser.List, world.Items.Rules.Recipes.All);
}
