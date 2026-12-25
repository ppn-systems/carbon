// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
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
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The crafting window (<c>[C]</c>): category tabs, the recipe list with its filters and the chosen recipe
/// (<see cref="CraftRecipePane"/>).
/// </summary>
internal sealed class CraftingModalWidget
{
    private const string TitleKey = "craft.title";

    private readonly CraftingText _text = new();
    private readonly RecipeSearch _search = new();
    private readonly CraftPlanner _planner = new();
    private readonly CraftRecipePane _pane = new();
    private readonly CraftList _list = new();
    private readonly CraftRowNotes _notes = new();
    private readonly CachedText[] _rowNames = CachedText.CreateArray(VisibleRows);
    private readonly ItemCardPopup _card = new();
    private readonly UiGlyphQueue _signs = new();
    private readonly UiTabStrip _tabs = new();
    private readonly UiScrollBar _scrollBar = new();
    private readonly Func<int, int> _rank;
    private readonly Func<uint, int> _stored;
    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private IWorldReadModel? _world;
    private int _activeTab;
    private bool _readyOnly;
    private bool _reveal;

    public CraftingModalWidget()
    {
        _rank = this.RankOf;
        _stored = id => _world!.CountInStorage(id);
    }

    /// <summary>Gets or sets the search box; its focus is what makes the keyboard type into it.</summary>
    public TextFieldBuffer SearchInput { get; set; } = new(maxLength: 32);

    /// <summary>Gets or sets the character's marks, which hold the pinned recipes.</summary>
    public CharacterMarks Marks
    {
        get => _pane.Marks;
        set => _pane.Marks = value;
    }

    /// <summary>Gets the recipe the right pane shows.</summary>
    internal ushort SelectedRecipeId => _pane.RecipeId;

    /// <summary>Gets the recipes the list holds, in order.</summary>
    internal CraftList List => _list;

    /// <summary>Gets the pane of the chosen recipe.</summary>
    internal CraftRecipePane Pane => _pane;

    /// <summary>Shows <paramref name="recipeId"/> in the right pane and scrolls the list to it.</summary>
    internal void Select(ushort recipeId)
    {
        _pane.Select(recipeId);
        _reveal = true;
    }

    /// <summary>Orders the recipes afresh: the window was opened.</summary>
    internal void Open()
    {
        _scrollBar.Release();
        _list.Invalidate();
    }

    public void Scroll(int delta) => _ = _list.Range.Step(delta);

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.ContainsWindow(in layout, mousePos);
    }

    /// <summary>Gets whether the close cross was hit.</summary>
    public static bool TryHitTestCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        return UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout)).Contains(mousePos);
    }

    public bool TryHandleClick(
        Vector2 mousePos,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        out ushort craftRecipeId,
        out ushort craftQuantity,
        bool shift = false)
    {
        _scrollBar.Release();
        craftRecipeId = 0;
        craftQuantity = 0;
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        if (!this.ContainsPoint(mousePos, viewportWidth, viewportHeight))
        {
            return false;
        }

        this.SearchInput.IsFocused = GetSearchRect(in layout).Contains(mousePos);
        if (this.SearchInput.IsFocused)
        {
            if (UiTextField.ClearRect(GetSearchRect(in layout)).Contains(mousePos))
            {
                this.SearchInput.Clear();
            }

            return true;
        }

        this.Refresh(world);
        int tab = UiTabStrip.HitTest(GetTabsRect(in layout), CraftingText.TabKeys.Length, mousePos);
        if (tab >= 0)
        {
            _activeTab = tab;
            this.Refresh(world);
            return true;
        }

        if (GetReadyRect(in layout).Contains(mousePos))
        {
            _readyOnly = !_readyOnly;
            this.Refresh(world);
            return true;
        }

        if (_scrollBar.HandlePointer(GetScrollTrackRect(in layout), _list.Range, mousePos, pressed: true, down: true))
        {
            return true;
        }

        UiRowList rows = this.Rows(in layout);
        if (rows.TryHit(mousePos, out int row))
        {
            _pane.Select((ushort)world.Items.Rules.Recipes.All[_list[row]].Id);
            return true;
        }

        if (!this.TryGetSelected(world, out CraftingRecipe? selected))
        {
            return true;
        }

        _pane.Plan(_planner, world, _slots, selected);
        CraftPaneClick click = _pane.HandleClick(mousePos, shift, in layout, selected);
        if (click.IngredientItemId != 0U)
        {
            this.SelectRecipeOf(world, click.IngredientItemId);
        }

        craftRecipeId = click.CraftRecipeId;
        craftQuantity = click.CraftQuantity;
        return true;
    }

    /// <summary>Follows a held scroll bar.</summary>
    public void Drag(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        if (_scrollBar.IsDragging)
        {
            _ = _scrollBar.HandlePointer(GetScrollTrackRect(in layout), _list.Range, mousePos, pressed: false, down: true);
        }
    }

    public void CollectFocus(HudFocusTargets targets, IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(targets);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        this.Refresh(world);
        for (int i = 0; i < CraftingText.TabKeys.Length; i++)
        {
            targets.Add(GetFilterTabRect(in layout, i));
        }

        targets.Add(GetReadyRect(in layout));
        targets.Add(GetSearchRect(in layout));
        UiRowList rows = this.Rows(in layout);
        for (int i = _list.Range.First; i < _list.Range.First + rows.Drawn; i++)
        {
            if (rows.TryGetRect(i, out RectangleF rect))
            {
                targets.Add(rect);
            }
        }

        ScrollBarFocus.AddPages(targets, GetScrollTrackRect(in layout), _list.Range);
        if (this.TryGetSelected(world, out CraftingRecipe? selected))
        {
            _pane.CollectFocus(targets, in layout, selected);
        }

        targets.Add(UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout)));
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        bool pointerDown = false,
        float time = 0f,
        bool reduceMotion = false)
    {
        ArgumentNullException.ThrowIfNull(skin);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        this.Refresh(world);
        RectangleF window = PlayerModalTabs.WindowRect(in layout);
        RectangleF close = UiWindowFrame.CloseRect(in window);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, mouseScreenPos, pointerDown));
        UiWindowFrame.DrawCloseCross(spriteBatch, skin, in window);

        _tabs.Draw(spriteBatch, skin, GetTabsRect(in layout), CraftingText.TabKeys.Length, _activeTab, time, reduceMotion);
        RectangleF ready = GetReadyRect(in layout);
        UiCheckBox.Draw(spriteBatch, skin, in ready, _readyOnly, mouseScreenPos is { } over && ready.Contains(over));
        RectangleF search = GetSearchRect(in layout);
        UiTextField.Draw(spriteBatch, skin, in search, this.SearchInput, mouseScreenPos is { } on && search.Contains(on), magnifier: true, clearable: true);

        UiSurface.DrawCard(spriteBatch, skin, GetListCardRect(in layout));
        UiRowList rows = this.Rows(in layout);
        for (int i = _list.Range.First; i < _list.Range.First + rows.Drawn; i++)
        {
            if (!rows.TryGetRect(i, out RectangleF row))
            {
                continue;
            }

            CraftingRecipe recipe = world.Items.Rules.Recipes.All[_list[i]];
            ItemRow.Draw(
                spriteBatch,
                skin,
                in row,
                ItemCellState.OfStack(world.Items.Rules, recipe.Output.ItemId, recipe.Output.Quantity),
                mouseScreenPos is { } mouse && row.Contains(mouse),
                recipe.Id == _pane.RecipeId);
            if (this.Marks.IsPinned(recipe.Id))
            {
                UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Star, new Vector2(row.Right - 9f, row.Y + 11f), UiPalette.TextWarm);
            }
        }

        _scrollBar.Draw(spriteBatch, skin, GetScrollTrackRect(in layout), _list.Range, mouseScreenPos, pointerDown);
        if (this.TryGetSelected(world, out CraftingRecipe? selected))
        {
            _pane.Plan(_planner, world, _slots, selected);
            _pane.DrawSkin(spriteBatch, skin, world, in layout, selected, mouseScreenPos, pointerDown);
        }
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        int viewportWidth,
        int viewportHeight,
        float time = 0f,
        GraphicsQuality quality = GraphicsQuality.High)
    {
        ArgumentNullException.ThrowIfNull(world);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        this.Refresh(world);
        UiRowList rows = this.Rows(in layout);
        for (int i = _list.Range.First; i < _list.Range.First + rows.Drawn; i++)
        {
            if (rows.TryGetRect(i, out RectangleF row))
            {
                CraftingRecipe recipe = world.Items.Rules.Recipes.All[_list[i]];
                ItemRow.DrawIcon(batch, art, in row, ItemCellState.OfStack(world.Items.Rules, recipe.Output.ItemId), time, quality);
            }
        }

        if (this.TryGetSelected(world, out CraftingRecipe? selected))
        {
            _pane.DrawGeometry(batch, world, art, in layout, selected, time, quality);
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos = null,
        bool pointerDown = false)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(world);
        BitmapFont font = fonts.Ui;
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(viewportWidth, viewportHeight);
        this.Refresh(world);
        this.DrawCellText(spriteBatch, skin, fonts, world, in layout);
        RectangleF window = PlayerModalTabs.WindowRect(in layout);
        UiWindowFrame.DrawTitle(
            spriteBatch, font, GameText.Get(TitleKey), layout.ContentX, layout.Oy, UiWindowFrame.CloseRect(in window).X - layout.ContentX - UiMetrics.Space2);

        for (int i = 0; i < CraftingText.TabKeys.Length; i++)
        {
            UiTabStrip.DrawText(spriteBatch, font, GameText.Get(CraftingText.TabKeys[i]), GetTabsRect(in layout), i, CraftingText.TabKeys.Length, i == _activeTab);
        }

        UiCheckBox.DrawText(spriteBatch, font, GameText.Get("craft.ready"), GetReadyRect(in layout), _readyOnly);
        UiTextField.DrawText(spriteBatch, skin, font, GetSearchRect(in layout), this.SearchInput, GameText.Get("craft.search"), magnifier: true, clearable: true);
        RectangleF count = GetCountRect(in layout);
        NineSliceUiSkin.DrawCenteredTruncatedText(
            spriteBatch,
            font,
            _text.Count(_list.Count, this.CraftableTotal(world)),
            in count,
            count.Width,
            UiPalette.TextMuted,
            UiPalette.TextOutline,
            UiMetrics.CaptionScale);

        UiRowList rows = this.Rows(in layout);
        for (int i = _list.Range.First; i < _list.Range.First + rows.Drawn; i++)
        {
            if (!rows.TryGetRect(i, out RectangleF row))
            {
                continue;
            }

            int shown = i - _list.Range.First;
            CraftingRecipe recipe = world.Items.Rules.Recipes.All[_list[i]];
            CraftOutlook outlook = _planner.Outlook(world, _slots, recipe);
            string name = world.Items.GetDisplayName(recipe.Output.ItemId);
            string label = recipe.Output.Quantity > 1
                ? _rowNames[shown].Format("craft.output", new TextArg("item", name), new TextArg("count", recipe.Output.Quantity))
                : name;
            ItemRow.DrawText(
                spriteBatch,
                skin,
                fonts,
                in row,
                ItemCellState.OfStack(world.Items.Rules, recipe.Output.ItemId),
                label,
                _notes.Get(shown, world.Items, recipe, outlook.Plan, _slots, _stored),
                right: 14f,
                cellText: false);
        }

        if (_list.Count == 0)
        {
            RectangleF card = GetListCardRect(in layout);
            NineSliceUiSkin.DrawCenteredTruncatedText(
                spriteBatch, font, GameText.Get("craft.no_recipes"), in card, card.Width - UiMetrics.Space4, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
        }

        if (this.TryGetSelected(world, out CraftingRecipe? selected))
        {
            _pane.Plan(_planner, world, _slots, selected);
            _pane.DrawText(spriteBatch, _signs, skin, fonts, world, _slots, in layout, selected, mouseScreenPos, pointerDown);
        }

        _signs.Draw(spriteBatch, skin);
    }

    /// <summary>Writes the recipe cells' numbers, which have a font of their own, before the window's words.</summary>
    private void DrawCellText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, IWorldReadModel world, in PlayerModalLayout layout)
    {
        UiRowList rows = this.Rows(in layout);
        for (int i = _list.Range.First; i < _list.Range.First + rows.Drawn; i++)
        {
            if (rows.TryGetRect(i, out RectangleF row))
            {
                uint output = world.Items.Rules.Recipes.All[_list[i]].Output.ItemId;
                ItemCell.DrawText(spriteBatch, skin, fonts, ItemRow.CellRect(in row), ItemCellState.OfStack(world.Items.Rules, output));
            }
        }
    }

    /// <summary>Draws the card of the hovered recipe row, or of the chosen recipe's items, on top of the window.</summary>
    internal void DrawCard(in HudWindowFrame frame)
    {
        if (frame.Mouse is not { } mouse)
        {
            _card.Hide();
            return;
        }

        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(frame.ViewportWidth, frame.ViewportHeight);
        IWorldReadModel world = frame.World;
        this.Refresh(world);
        uint itemId;
        int quantity;
        UiRowList rows = this.Rows(in layout);
        if (rows.TryHit(mouse, out int row) && rows.TryGetRect(row, out RectangleF anchor))
        {
            CraftingRecipe recipe = world.Items.Rules.Recipes.All[_list[row]];
            (itemId, quantity) = (recipe.Output.ItemId, recipe.Output.Quantity);
        }
        else if (!this.TryGetSelected(world, out CraftingRecipe? selected) || !_pane.TryGetHovered(mouse, in layout, selected, out itemId, out quantity, out anchor))
        {
            _card.Hide();
            return;
        }

        ItemRules rules = world.Items.Rules;
        float durability = rules.Items.TryGet(itemId, out ItemArchetype? def) ? def.MaxDurability : 0f;
        ItemSlot output = new(itemId, quantity, Durability: durability);
        _card.Render(in frame, in output, in anchor);
    }

    private UiRowList Rows(in PlayerModalLayout layout) => new(GetListBounds(in layout), ItemRow.Height, ItemRow.Pitch, _list.Range);

    // The row of the chosen recipe, or -1 when a filter hides it.
    private int ChosenRow(ItemRules rules) =>
        rules.Recipes.TryGet(_pane.RecipeId, out CraftingRecipe? chosen) ? _list.RowOf(rules.Recipes.All.IndexOf(chosen)) : -1;

    private bool TryGetSelected(IWorldReadModel world, [NotNullWhen(true)] out CraftingRecipe? selected) => world.Items.Rules.Recipes.TryGet(_pane.RecipeId, out selected);

    private int CraftableTotal(IWorldReadModel world)
    {
        ReadOnlySpan<CraftingRecipe> recipes = world.Items.Rules.Recipes.All;
        int total = 0;
        for (int i = 0; i < recipes.Length; i++)
        {
            total += recipes[i].Station == CraftingStation.Furnace ? 0 : 1;
        }

        return total;
    }

    // Copies the bag, and orders the list again when a filter or the tables changed.
    private void Refresh(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
        world.CopyInventorySlots(_slots);
        _ = _search.SetQuery(this.SearchInput.Text);
        ItemRules rules = world.Items.Rules;
        (object?, int, int, bool, string) key = (rules.Recipes, GameText.Current.Version, _activeTab, _readyOnly, this.SearchInput.Text);
        if (_list.Refresh(key, rules.Recipes.All.Length, _rank) && !_reveal)
        {
            this.KeepSelectionListed(rules);
        }

        if (_list.Count > 0 && !_pane.IsChosen)
        {
            _pane.Suggest((ushort)rules.Recipes.All[_list[0]].Id);
        }

        _list.Range.Resize(_list.Count, VisibleRows);
        if (_reveal)
        {
            _reveal = false;
            int chosen = this.ChosenRow(rules);
            if (chosen >= 0)
            {
                _ = _list.Range.Reveal(chosen);
            }
        }
    }

    private void KeepSelectionListed(ItemRules rules)
    {
        if (this.ChosenRow(rules) >= 0)
        {
            return;
        }

        // A filter hid the chosen recipe: the first one left stands in for it.
        if (_list.Count > 0)
        {
            _pane.Select((ushort)rules.Recipes.All[_list[0]].Id);
        }
    }

    // What can be made stands first, what lacks material last; -1 leaves the recipe out.
    private int RankOf(int index)
    {
        ItemRules rules = _world!.Items.Rules;
        CraftingRecipe recipe = rules.Recipes.All[index];

        // Furnace recipes are smelted over time in a placed furnace's own window, never crafted here (ADR-053).
        if (recipe.Station == CraftingStation.Furnace ||
            !this.InCategory(rules, recipe) ||
            !_search.Matches(_world.Items, index) ||
            (_readyOnly && !CraftStock.CanCraft(_world, _slots, recipe)))
        {
            return -1;
        }

        return _planner.Outlook(_world, _slots, recipe).Plan.Block switch
        {
            CraftBlock.None => 0,
            CraftBlock.Materials => 2,
            CraftBlock.Station or CraftBlock.Gold or CraftBlock.Room or _ => 1,
        };
    }

    private bool InCategory(ItemRules rules, CraftingRecipe recipe)
    {
        if (_activeTab == 0)
        {
            return true;
        }

        if (!rules.Items.TryGet(recipe.Output.ItemId, out ItemArchetype? def))
        {
            return false;
        }

        return _activeTab switch
        {
            1 => def.Category == ItemCategory.Weapon,
            2 => def.Category == ItemCategory.Armor,
            3 => def.Category == ItemCategory.Tool,
            4 => def.Category == ItemCategory.Placeable || (def.Category == ItemCategory.Tool && (def.Capabilities & ToolCapabilities.Build) != 0),
            5 => def.Category == ItemCategory.Consumable,
            _ => true,
        };
    }

    // Shows the recipe that makes the item. A raw material and an item only a furnace makes (ADR-053) have none here.
    private void SelectRecipeOf(IWorldReadModel world, uint itemId)
    {
        ReadOnlySpan<CraftingRecipe> recipes = world.Items.Rules.Recipes.All;
        for (int i = 0; i < recipes.Length; i++)
        {
            if (recipes[i].Output.ItemId != itemId || recipes[i].Station == CraftingStation.Furnace)
            {
                continue;
            }

            _activeTab = 0;
            _readyOnly = false;
            this.SearchInput.Clear();
            this.Select((ushort)recipes[i].Id);
            this.Refresh(world);
            return;
        }
    }
}
