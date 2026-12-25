// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Sources;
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
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Survival.Food;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The right side of the crafting window: what the chosen recipe makes, what it takes, how many crafts and the button.
/// </summary>
internal sealed class CraftRecipePane
{
    /// <summary>The colour of an ingredient that is short.</summary>
    internal static readonly ColorRgba Missing = new(240, 82, 82, 255);

    private const float SourceLead = 8f;

    private readonly CraftingText _text = new();
    private readonly CachedLabel<int> _quantityLabel = new();
    private (uint Item, ItemRules? Rules, FoodCatalog? Foods, int Language) _summaryKey;
    private string _summary = string.Empty;
    private readonly (uint Item, ItemRules? Rules, int Language)[] _sourceKeys = new (uint, ItemRules?, int)[MaxIngredientRows];
    private readonly string[] _sources = new string[MaxIngredientRows];
    private int _quantity = 1;
    private CraftOutlook _outlook;

    /// <summary>Gets the recipe the pane shows.</summary>
    public ushort RecipeId { get; private set; } = 1;

    /// <summary>Gets whether the player chose the recipe; until then the window shows the first one it lists.</summary>
    public bool IsChosen { get; private set; }

    /// <summary>Gets or sets the character's marks, which hold the pinned recipes.</summary>
    public CharacterMarks Marks { get; set; } = new();

    /// <summary>Gets the fee the chosen quantity takes.</summary>
    public long BatchFee => _outlook.Fee * _quantity;

    /// <summary>Gets the units of <paramref name="ingredient"/> the chosen quantity takes.</summary>
    public int BatchNeed(in RecipeIngredient ingredient) => ingredient.Quantity * _quantity;

    /// <summary>Shows the recipe the list puts first, without counting as the player's choice.</summary>
    public void Suggest(ushort recipeId)
    {
        if (!this.IsChosen)
        {
            this.Show(recipeId);
        }
    }

    public void Select(ushort recipeId)
    {
        this.IsChosen = true;
        this.Show(recipeId);
    }

    private void Show(ushort recipeId)
    {
        if (recipeId != this.RecipeId)
        {
            _quantity = 1;
        }

        this.RecipeId = recipeId;
    }

    /// <summary>Plans the chosen recipe and keeps the quantity within what it allows.</summary>
    public void Plan(CraftPlanner planner, IWorldReadModel world, ReadOnlySpan<ItemSlot> slots, CraftingRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(planner);
        _outlook = planner.Outlook(world, slots, recipe);
        _quantity = Math.Clamp(_quantity, 1, Math.Max(1, _outlook.Plan.Max));
    }

    public CraftPaneClick HandleClick(Vector2 mouse, bool shift, in PlayerModalLayout layout, CraftingRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        int max = Math.Max(1, _outlook.Plan.Max);
        RectangleF stepper = GetStepperRect(in layout);
        int step = shift ? UiStepper.ShiftStep : 1;
        switch (UiStepper.HitTest(in stepper, hasMax: true, mouse))
        {
            case UiStepperPart.Minus:
                _quantity = Math.Max(1, _quantity - step);
                return default;
            case UiStepperPart.Plus:
                _quantity = Math.Min(max, _quantity + step);
                return default;
            case UiStepperPart.Max:
                _quantity = max;
                return default;
            case UiStepperPart.None:
            default:
                break;
        }

        if (GetPinRect(in layout).Contains(mouse))
        {
            _ = this.Marks.TryTogglePin(recipe.Id);
            return default;
        }

        for (int i = 0; i < Math.Min(recipe.Ingredients.Count, MaxIngredientRows); i++)
        {
            if (GetIngredientRect(in layout, i).Contains(mouse))
            {
                return new CraftPaneClick(IngredientItemId: recipe.Ingredients[i].ItemId);
            }
        }

        return GetCraftButtonRect(in layout).Contains(mouse) && _outlook.Plan.Block == CraftBlock.None
            ? new CraftPaneClick((ushort)recipe.Id, (ushort)_quantity)
            : default;
    }

    public void CollectFocus(HudFocusTargets targets, in PlayerModalLayout layout, CraftingRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(recipe);
        targets.Add(GetPinRect(in layout));
        for (int i = 0; i < Math.Min(recipe.Ingredients.Count, MaxIngredientRows); i++)
        {
            targets.Add(GetIngredientRect(in layout, i));
        }

        RectangleF stepper = GetStepperRect(in layout);
        targets.Add(UiStepper.MinusRect(in stepper));
        targets.Add(UiStepper.PlusRect(in stepper, hasMax: true));
        targets.Add(UiStepper.MaxRect(in stepper));
        targets.Add(GetCraftButtonRect(in layout));
    }

    /// <summary>Gets the item under <paramref name="mouse"/>, for its card.</summary>
    public bool TryGetHovered(Vector2 mouse, in PlayerModalLayout layout, CraftingRecipe recipe, out uint itemId, out int quantity, out RectangleF anchor)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        anchor = GetOutputIconRect(in layout);
        if (anchor.Contains(mouse))
        {
            (itemId, quantity) = (recipe.Output.ItemId, recipe.Output.Quantity);
            return true;
        }

        for (int i = 0; i < Math.Min(recipe.Ingredients.Count, MaxIngredientRows); i++)
        {
            anchor = GetIngredientRect(in layout, i);
            if (anchor.Contains(mouse))
            {
                (itemId, quantity) = (recipe.Ingredients[i].ItemId, recipe.Ingredients[i].Quantity);
                return true;
            }
        }

        (itemId, quantity) = (0U, 0);
        return false;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldReadModel world,
        in PlayerModalLayout layout,
        CraftingRecipe recipe,
        Vector2? mouse,
        bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(recipe);
        UiSurface.DrawCard(spriteBatch, skin, GetRightPaneRect(in layout));
        RectangleF cell = GetOutputIconRect(in layout);
        ItemCell.Draw(spriteBatch, skin, in cell, this.OutputState(world, recipe) with { Hover = mouse is { } m && cell.Contains(m) });

        RectangleF pin = GetPinRect(in layout);
        bool pinned = this.Marks.IsPinned(recipe.Id);
        UiButton.Draw(spriteBatch, skin, in pin, UiButtonKind.Secondary, UiButton.Resolve(in pin, mouse, pointerDown, this.CanPin(recipe.Id)));
        if (pinned)
        {
            skin.DrawEdge(spriteBatch, in pin, UiSide.Bottom, 3f, UiPalette.Ember);
        }

        for (int i = 0; i < Math.Min(recipe.Ingredients.Count, MaxIngredientRows); i++)
        {
            RectangleF row = GetIngredientRect(in layout, i);
            ItemRow.Draw(spriteBatch, skin, in row, ItemCellState.OfStack(world.Items.Rules, recipe.Ingredients[i].ItemId), mouse is { } over && row.Contains(over), chosen: false);
        }

        RectangleF stepper = GetStepperRect(in layout);
        UiStepper.Draw(spriteBatch, skin, in stepper, _quantity, 1, _outlook.Plan.Max, hasMax: true, mouse, pointerDown);
        RectangleF craft = GetCraftButtonRect(in layout);
        UiButton.Draw(spriteBatch, skin, in craft, UiButtonKind.Primary, UiButton.Resolve(in craft, mouse, pointerDown, _outlook.Plan.Block == CraftBlock.None));
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        in PlayerModalLayout layout,
        CraftingRecipe recipe,
        float time,
        GraphicsQuality quality)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(recipe);
        ItemCell.DrawIcon(batch, art, GetOutputIconRect(in layout), this.OutputState(world, recipe), time, quality);
        for (int i = 0; i < Math.Min(recipe.Ingredients.Count, MaxIngredientRows); i++)
        {
            ItemRow.DrawIcon(batch, art, GetIngredientRect(in layout, i), ItemCellState.OfStack(world.Items.Rules, recipe.Ingredients[i].ItemId), time, quality);
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldReadModel world,
        ReadOnlySpan<ItemSlot> slots,
        in PlayerModalLayout layout,
        CraftingRecipe recipe,
        Vector2? mouse,
        bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(recipe);
        BitmapFont font = fonts.Ui;
        this.DrawHead(spriteBatch, font, world, slots, in layout, recipe);
        RectangleF pin = GetPinRect(in layout);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get(this.Marks.IsPinned(recipe.Id) ? "craft.unpin" : "craft.pin"), in pin, UiButton.Resolve(in pin, mouse, pointerDown, this.CanPin(recipe.Id)));
        _ = TwoLineText.Draw(spriteBatch, font, this.Summary(world, recipe.Output.ItemId), GetUseRect(in layout), UiPalette.TextPrimary);

        for (int i = 0; i < Math.Min(recipe.Ingredients.Count, MaxIngredientRows); i++)
        {
            this.DrawIngredient(spriteBatch, skin, fonts, world, slots, GetIngredientRect(in layout, i), recipe.Ingredients[i], i);
        }

        this.DrawFoot(spriteBatch, skin, font, world, in layout, recipe, mouse, pointerDown);
    }

    /// <summary>
    /// Gets what a missing ingredient's row says about where it comes from: its "Found" line, that a furnace smelts it, or
    /// nothing for one crafted here. Built again only when the row's item, the tables or the language change.
    /// </summary>
    public string MissingSource(SyncedItemCatalog items, int row, uint itemId)
    {
        ArgumentNullException.ThrowIfNull(items);
        if ((uint)row >= MaxIngredientRows)
        {
            return string.Empty;
        }

        (uint, ItemRules?, int) key = (itemId, items.Rules, GameText.Current.Version);
        if (_sourceKeys[row] != key)
        {
            _sourceKeys[row] = key;
            _sources[row] = DescribeSource(items.Rules, itemId);
        }

        return _sources[row];
    }

    private static string DescribeSource(ItemRules rules, uint itemId)
    {
        string found = rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry) ? ItemSources.Line(entry.Code) : string.Empty;
        if (found.Length > 0)
        {
            return found;
        }

        bool smelted = false;
        ReadOnlySpan<CraftingRecipe> recipes = rules.Recipes.All;
        for (int i = 0; i < recipes.Length; i++)
        {
            if (recipes[i].Output.ItemId == itemId)
            {
                if (recipes[i].Station != CraftingStation.Furnace)
                {
                    return string.Empty;
                }

                smelted = true;
            }
        }

        return smelted ? GameText.Get("found.smelted") : string.Empty;
    }

    private ItemCellState OutputState(IWorldReadModel world, CraftingRecipe recipe) =>
        ItemCellState.OfStack(world.Items.Rules, recipe.Output.ItemId, recipe.Output.Quantity);

    private bool CanPin(uint recipeId) => this.Marks.IsPinned(recipeId) || this.Marks.Pins.Count < CharacterMarks.MaxPins;

    private void DrawHead(SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, ReadOnlySpan<ItemSlot> slots, in PlayerModalLayout layout, CraftingRecipe recipe)
    {
        RectangleF cell = GetOutputIconRect(in layout);
        RectangleF pane = GetRightPaneRect(in layout);
        float left = cell.Right + UiMetrics.Space2;
        float wide = pane.Right - UiMetrics.CardInset - left;
        uint outId = recipe.Output.ItemId;
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            _text.Title(world.Items.GetDisplayName(outId), recipe.Output.Quantity),
            new Vector2(left, cell.Y - 1f),
            GetPinRect(in layout).X - UiMetrics.Space2 - left,
            UiPalette.TextWarm,
            UiPalette.TextOutline,
            UiMetrics.TitleScale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch, font, _text.Owned(PlayerInventoryLayout.CountItem(slots, outId)), new Vector2(left, cell.Y + 24f), wide, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
        ColorRgba station = recipe.Station == CraftingStation.None ? UiPalette.TextMuted : _outlook.InReach ? UiPalette.SuccessText : UiPalette.DangerText;
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch, font, _text.Station(recipe.Station, _outlook.InReach), new Vector2(left, cell.Y + 42f), wide, station, UiPalette.TextOutline, UiMetrics.BodyScale);
    }

    private void DrawIngredient(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldReadModel world,
        ReadOnlySpan<ItemSlot> slots,
        in RectangleF row,
        in RecipeIngredient ingredient,
        int index)
    {
        BitmapFont font = fonts.Ui;
        int have = PlayerInventoryLayout.CountItem(slots, ingredient.ItemId);
        int stored = world.CountInStorage(ingredient.ItemId);
        int need = this.BatchNeed(in ingredient);
        bool enough = have + stored >= need;
        string count = _text.IngredientCount(index, have, stored, need);
        float countWidth = font.MeasureString(count, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
        float countLeft = row.Right - UiMetrics.Space1 - countWidth;
        float textY = MathF.Floor(row.Y + ((row.Height - (font.LineHeight * UiMetrics.BodyScale)) * 0.5f));
        spriteBatch.DrawOutlinedString(font, count, new Vector2(countLeft, textY), enough ? UiPalette.SuccessText : Missing, UiPalette.TextOutline, 1, UiMetrics.BodyScale);
        float nameRight = countLeft - UiMetrics.Space2;
        if (!enough)
        {
            float side = UiPixelGlyphs.Side(skin.PixelScale);
            UiPixelGlyphs.Draw(spriteBatch, skin, UiPixelGlyph.Cross, new Vector2(MathF.Floor(countLeft - UiMetrics.Space1 - (side * 0.5f)), MathF.Floor(row.Y + (row.Height * 0.5f))), Missing);
            nameRight = countLeft - side - (UiMetrics.Space1 * 2f);
        }

        string name = world.Items.GetDisplayName(ingredient.ItemId);
        float left = row.X + 32f;
        float nameWidth = MathF.Min(nameRight - left, font.MeasureString(name, TextLayoutOptions.Default, UiMetrics.BodyScale).Width + 1f);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, name, new Vector2(left, textY), nameRight - left, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
        float sourceLeft = left + nameWidth + SourceLead;
        if (!enough && nameRight - sourceLeft > 40f && this.MissingSource(world.Items, index, ingredient.ItemId) is { Length: > 0 } source)
        {
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch, font, source, new Vector2(sourceLeft, textY + 1f), nameRight - sourceLeft, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.CaptionScale);
        }
    }

    private void DrawFoot(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        IWorldReadModel world,
        in PlayerModalLayout layout,
        CraftingRecipe recipe,
        Vector2? mouse,
        bool pointerDown)
    {
        RectangleF stepper = GetStepperRect(in layout);
        UiStepper.DrawText(spriteBatch, font, in stepper, _quantityLabel.Get(_quantity, static q => $"{q}"), GameText.Get("craft.max"));
        if (_outlook.FeeKnown && _outlook.Fee > 0)
        {
            RectangleF fee = GetFeeRect(in layout);
            bool affordable = world.LocalPlayerGold >= this.BatchFee;
            float width = MoneyText.Measure(skin, font, this.BatchFee);
            Vector2 at = new(MathF.Floor(fee.Right - width), fee.Y + (fee.Height * 0.5f));
            MoneyText.DrawSign(spriteBatch, skin, at, diamond: false, affordable);
            MoneyText.DrawText(spriteBatch, skin, font, this.BatchFee, at, diamond: false, affordable);
        }

        if (_outlook.Plan.Block != CraftBlock.None)
        {
            _ = TwoLineText.Draw(spriteBatch, font, _text.Reason(_outlook.Plan.Block, recipe.Station), GetReasonRect(in layout), UiPalette.DangerText, centered: true);
        }

        RectangleF craft = GetCraftButtonRect(in layout);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("craft.craft_button"), in craft, UiButton.Resolve(in craft, mouse, pointerDown, _outlook.Plan.Block == CraftBlock.None));
    }

    private string Summary(IWorldReadModel world, uint itemId)
    {
        (uint, ItemRules?, FoodCatalog?, int) key = (itemId, world.Items.Rules, world.Foods.Current, GameText.Current.Version);
        if (key != _summaryKey)
        {
            _summaryKey = key;
            _summary = ItemSummary.Of(world.Items, itemId, world.Foods);
        }

        return _summary;
    }
}
