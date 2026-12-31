// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Codex.Compendium;

/// <summary>
/// Beside the item card: what the chosen item is made of, as rows with their own cards, and where it is found, without
/// any rate. It tells nothing of an item never found.
/// </summary>
internal sealed class CodexItemUses
{
    private readonly ItemCardPopup _card;
    private readonly List<string> _sourceNames = new(4);
    private readonly List<CodexRecipeLine> _lines = new(16);
    private readonly UiScrollBar _bar = new();
    private ScrollRange _range = new();
    private uint _scrolled;
    private readonly IWorldCombatView _combat;
    private readonly IWorldInventoryView _inventory;
    private readonly ICodexSession _codex;

    public CodexItemUses(IWorldCombatView combat, IWorldInventoryView inventory, ICodexSession codex)
    {
        _card = new ItemCardPopup(combat, inventory, comparesHeld: false);
        _combat = combat;
        _inventory = inventory;
        _codex = codex;
    }

    private (ItemRules? Rules, uint Item, int Language) _namesKey;
    private ItemSource[] _sources = [];
    private CraftingStation? _station;
    private uint _itemId;

    /// <summary>Gets the number of rows of materials, with the headings between the recipes.</summary>
    public int IngredientCount => _lines.Count;

    public IReadOnlyList<string> SourceNames => _sourceNames;

    /// <summary>Gets whether the materials overflow their place.</summary>
    public bool Scrolls => _range.IsScrollable;

    public void Prepare(uint itemId, in CodexModalLayout modal, CodexModalState state)
    {
        bool known = CodexDiscovery.Item(_combat, _codex, itemId);
        _itemId = known ? itemId : 0U;
        _range = state.RecipeScroll;
        if (_scrolled != itemId)
        {
            // Another item's materials start at their top.
            _scrolled = itemId;
            _ = _range.MoveTo(0);
        }

        (ItemRules?, uint, int) key = (_inventory.Items.Rules, _itemId, GameText.Current.Version);
        if (key != _namesKey)
        {
            this.ListRecipes(_inventory.Items.Rules, _itemId);
            this.ListSources(known, itemId, key);
        }

        new CodexCompendiumLayout(modal).FitIngredients(_range, this.IngredientCount, _sources.Length);
    }

    // Every way to make the item: the first as it is, each other one under a heading that names its station.
    private void ListRecipes(ItemRules rules, uint itemId)
    {
        _lines.Clear();
        _station = null;
        ReadOnlySpan<CraftingRecipe> recipes = rules.Recipes.All;
        for (int r = 0; itemId != 0U && r < recipes.Length; r++)
        {
            CraftingRecipe recipe = recipes[r];
            if (recipe.Output.ItemId != itemId)
            {
                continue;
            }

            if (_station is null)
            {
                _station = recipe.Station;
            }
            else
            {
                _lines.Add(new CodexRecipeLine(0U, 0, GameText.Format("codex.recipe_or", new TextArg("station", GameText.Get(CraftingStationNames.Key(recipe.Station))))));
            }

            for (int i = 0; i < recipe.Ingredients.Count; i++)
            {
                _lines.Add(new CodexRecipeLine(recipe.Ingredients[i].ItemId, recipe.Ingredients[i].Quantity, null));
            }
        }
    }

    private void ListSources(bool known, uint itemId, (ItemRules?, uint, int) key)
    {
        _namesKey = key;
        _sourceNames.Clear();
        _sources = known && _inventory.Items.Rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry) && entry is not null &&
            ItemSources.All.TryGetValue(entry.Code, out ItemSource[]? found) ? found : [];
        for (int i = 0; i < _sources.Length; i++)
        {
            _sourceNames.Add(ItemSources.Name(in _sources[i]));
        }
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexCompendiumLayout layout = new(frame.Layout);
        UiRowList rows = layout.IngredientRows(_range, _sources.Length);
        for (int i = _range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            if (_lines[i].IsMaterial)
            {
                ItemRow.Draw(spriteBatch, skin, in row, this.State(i), Over(row, frame.Mouse),
                    chosen: false);
            }
        }

        _bar.Draw(spriteBatch, skin, layout.IngredientTrack(_range, _sources.Length), _range, frame.Mouse);
        for (int i = 0; i < _sources.Length; i++)
        {
            RectangleF row = layout.SourceRect(this.RowsShown, i);
            UiRow.Draw(spriteBatch, skin, in row, Opens(in _sources[i]) && Over(row, frame.Mouse));
        }
    }

    public void DrawGeometry(GeometryBatch batch, in CodexFrame frame)
    {
        UiRowList rows = new CodexCompendiumLayout(frame.Layout).IngredientRows(_range, _sources.Length);
        for (int i = _range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            if (_lines[i].IsMaterial)
            {
                ItemRow.DrawIcon(batch, frame.Art, in row, this.State(i), frame.Time, frame.Quality);
            }
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, in CodexFrame frame)
    {
        CodexCompendiumLayout layout = new(frame.Layout);
        BitmapFont font = frame.Font;
        RectangleF column = layout.UsesColumn;
        if (_station is { } station)
        {
            CodexText.At(spriteBatch, font, GameText.Get("codex.recipe_header"), column.X, column.Y, column.Width, UiPalette.TextWarm);
            CodexText.At(
                spriteBatch, font, GameText.Get(CraftingStationNames.Key(station)), column.X, column.Y + CodexCompendiumLayout.CaptionHeight,
                column.Width, UiPalette.TextMuted, UiMetrics.CaptionScale);
        }

        UiRowList rows = layout.IngredientRows(_range, _sources.Length);
        for (int i = _range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            CodexRecipeLine ingredient = _lines[i];
            if (ingredient.Heading is { } heading)
            {
                CodexText.Middle(spriteBatch, font, heading, new RectangleF(row.X + 4f, row.Y, row.Width - 8f, row.Height), UiPalette.TextWarm);
                continue;
            }

            RectangleF cell = ItemRow.CellRect(in row);
            ItemCellState state = this.State(i);
            if (state.Empty)
            {
                UiText.DrawCenteredTruncatedText(spriteBatch, font, "?", in cell, cell.Width, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
            }

            ItemCell.DrawText(spriteBatch, skin, frame.Fonts, in cell, in state);
            string name = state.Empty ? GameText.Get("codex.unknown_entry") : Name(_inventory.Items.Rules, ingredient.ItemId);
            float x = cell.Right + UiMetrics.Space2;
            float width = row.Right - x - UiMetrics.Space1;
            ColorRgba color = state.Empty ? UiPalette.TextMuted : UiPalette.TextPrimary;

            // A name of one line stands at the middle of its row, a longer one takes two.
            if (font.MeasureString(name, TextLayoutOptions.Default, UiMetrics.BodyScale).Width <= width)
            {
                CodexText.Middle(spriteBatch, font, name, new RectangleF(x, row.Y, width, row.Height), color);
            }
            else
            {
                _ = TwoLineText.Draw(spriteBatch, font, name, new RectangleF(x, row.Y + 7f, width, 30f), color);
            }
        }

        if (_sources.Length > 0)
        {
            RectangleF first = layout.SourceRect(this.RowsShown, 0);
            CodexText.At(spriteBatch, font, GameText.Get("codex.sources_header"), column.X, first.Y - CodexCompendiumLayout.CaptionHeight, column.Width, UiPalette.TextWarm);
        }

        for (int i = 0; i < _sources.Length; i++)
        {
            RectangleF row = layout.SourceRect(this.RowsShown, i);
            CodexText.Middle(spriteBatch, font, _sourceNames[i], new RectangleF(row.X + 8f, row.Y, row.Width - 12f, row.Height), UiPalette.TextPrimary);
        }
    }

    public void DrawOverlay(in CodexFrame frame)
    {
        CodexCompendiumLayout layout = new(frame.Layout);
        if (frame.Mouse is { } mouse && layout.IngredientRows(_range, _sources.Length).TryHit(mouse, out int index) &&
            _lines[index].IsMaterial && !this.State(index).Empty)
        {
            _ = layout.IngredientRows(_range, _sources.Length).TryGetRect(index, out RectangleF row);
            ItemSlot item = CodexItemDetail.Sample(_inventory, _lines[index].ItemId);
            _card.Render(frame.CardSurface, in item, in row);
            return;
        }

        _card.Hide();
    }

    public void HandleClick(Vector2 point, in CodexModalLayout modal, CodexModalState state)
    {
        CodexCompendiumLayout layout = new(modal);
        if (_bar.HandlePointer(layout.IngredientTrack(_range, _sources.Length), _range, point, pressed: true, down: true))
        {
            return;
        }

        if (layout.IngredientRows(_range, _sources.Length).TryHit(point, out int index) && _lines[index].IsMaterial)
        {
            state.ShowItem((ushort)_lines[index].ItemId);
            return;
        }

        for (int i = 0; i < _sources.Length; i++)
        {
            if (Opens(in _sources[i]) && layout.SourceRect(this.RowsShown, i).Contains(point))
            {
                state.ShowMonster(this.ArchetypeOf(_sources[i].Id));
                return;
            }
        }
    }

    /// <summary>Moves the materials by <paramref name="rows"/>.</summary>
    public void Scroll(int rows) => _ = _range.Step(rows);

    public void Drag(Vector2 point, bool down, in CodexModalLayout modal) =>
        _ = _bar.HandlePointer(new CodexCompendiumLayout(modal).IngredientTrack(_range, _sources.Length), _range, point, pressed: false, down);

    public void CollectFocus(HudFocusTargets targets, in CodexModalLayout modal)
    {
        CodexCompendiumLayout layout = new(modal);
        UiRowList rows = layout.IngredientRows(_range, _sources.Length);
        for (int i = _range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            if (_lines[i].IsMaterial)
            {
                targets.Add(row);
            }
        }

        for (int i = 0; i < _sources.Length; i++)
        {
            if (Opens(in _sources[i]))
            {
                targets.Add(layout.SourceRect(this.RowsShown, i));
            }
        }
    }

    // The rows of materials on the page, which the sources stand under.
    private int RowsShown => Math.Min(_range.Visible, this.IngredientCount);

    private ushort ArchetypeOf(string monsterId)
    {
        ReadOnlySpan<MonsterDefinition> all = _combat.Monsters.Current.Definitions;
        for (int i = 0; i < all.Length; i++)
        {
            if (string.Equals(all[i].Id, monsterId, StringComparison.Ordinal))
            {
                return all[i].ArchetypeId;
            }
        }

        return 0;
    }

    private static bool Opens(in ItemSource source) => source.Kind == ItemSourceKind.Monster;

    private static bool Over(in RectangleF rect, Vector2? mouse) => mouse is { } point && rect.Contains(point);

    private ItemCellState State(int index)
    {
        CodexRecipeLine ingredient = _lines[index];
        return CodexDiscovery.Item(_combat, _codex, ingredient.ItemId)
            ? ItemCellState.OfStack(_inventory.Items.Rules, ingredient.ItemId, ingredient.Quantity)
            : new ItemCellState { Empty = true };
    }

    private static string Name(ItemRules rules, uint itemId) =>
        rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry) && entry is not null
            ? GameText.ItemName(entry.Code, entry.Name)
            : rules.GetDisplayName(itemId);
}
