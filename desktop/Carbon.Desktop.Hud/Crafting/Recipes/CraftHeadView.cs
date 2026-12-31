// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Ui.Controls.Text;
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
using Carbon.Survival.Food;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>The head of the chosen recipe: what it makes, what it is good for, the station and how many are owned.</summary>
internal sealed class CraftHeadView
{
    private const float ResultSize = 80f;

    private readonly CraftingText _text = new();
    private readonly CraftResult _result = new();
    private readonly ThingStage _stage = new();
    private readonly CachedLabel<int> _rise = new();
    private (uint Item, ItemRules? Rules, FoodCatalog? Foods, int Language) _summaryKey;
    private string _summary = string.Empty;
    private float _time;
    private bool _reduceMotion;

    /// <summary>Forgets what was made: the window was opened.</summary>
    public void Forget() => _result.Forget();

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in PlayerModalLayout layout)
    {
        RectangleF stage = GetStageRect(in layout);
        ThingStage.DrawWell(spriteBatch, skin, in stage);
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldInventoryView inventory,
        IVectorArtLibrary? art,
        in PlayerModalLayout layout,
        CraftingRecipe recipe,
        ReadOnlySpan<ItemSlot> slots,
        float time,
        in ThingStageStyle style)
    {
        _time = time;
        _reduceMotion = style.ReduceMotion;
        if (_result.Follow(recipe.Id, PlayerInventoryLayout.CountItem(slots, recipe.Output.ItemId), time))
        {
            _stage.Arrive(time);
        }

        RectangleF stage = GetStageRect(in layout);
        _stage.DrawThing(batch, art, OutputState(inventory, recipe), in stage, stage.Center, ResultSize, time, in style);
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldInventoryView inventory,
        ReadOnlySpan<ItemSlot> slots,
        in PlayerModalLayout layout,
        CraftingRecipe recipe,
        bool inReach)
    {
        this.DrawNames(spriteBatch, font, inventory, slots, in layout, recipe, inReach);
        _ = TwoLineText.Draw(spriteBatch, font, this.Summary(inventory, recipe.Output.ItemId), GetUseRect(in layout), UiPalette.TextPrimary);
        this.DrawRise(spriteBatch, font, GetStageRect(in layout));
    }

    private static ItemCellState OutputState(IWorldInventoryView inventory, CraftingRecipe recipe) =>
        ItemCellState.OfStack(inventory.Items.Rules, recipe.Output.ItemId, recipe.Output.Quantity);

    // How many more the player has now, over the stage for a moment.
    private void DrawRise(SpriteBatch spriteBatch, BitmapFont font, in RectangleF stage)
    {
        int rise = _result.Rise(_time);
        if (rise <= 0)
        {
            return;
        }

        string text = _rise.Get(rise, static r => $"+{r}");
        float scale = UiMetrics.TitleScale * ForgeNumberMotion.Scale(_result.Since(_time), _reduceMotion);
        float width = font.MeasureString(text, TextLayoutOptions.Default, scale).Width;
        spriteBatch.DrawOutlinedString(
            font,
            text,
            new Vector2(MathF.Floor(stage.X + ((stage.Width - width) * 0.5f)), stage.Y + UiMetrics.Space1),
            UiPalette.SuccessText,
            UiPalette.TextOutline,
            scale);
    }

    /// <summary>Gets the scale the name is written at: smaller than a title only when it is wider than its room.</summary>
    internal static float TitleScale(BitmapFont font, string title, float room)
    {
        float width = font.MeasureString(title, TextLayoutOptions.Default, UiMetrics.TitleScale).Width;
        return width <= room ? UiMetrics.TitleScale : MathF.Max(UiMetrics.BodyScale, UiMetrics.TitleScale * room / width);
    }

    // The name; under what it is good for, the station at the left and how many are owned at the right.
    private void DrawNames(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, ReadOnlySpan<ItemSlot> slots,
        in PlayerModalLayout layout, CraftingRecipe recipe, bool inReach)
    {
        RectangleF use = GetUseRect(in layout);
        float top = GetStageRect(in layout).Y;
        float line = GetStageRect(in layout).Bottom - 18f;
        uint outId = recipe.Output.ItemId;
        string title = _text.Title(inventory.Items.GetDisplayName(outId), recipe.Output.Quantity);
        float room = use.Width;
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, title, new Vector2(use.X, top + 2f), room, UiPalette.TextWarm, UiPalette.TextOutline, TitleScale(font, title, room));
        string owned = _text.Owned(PlayerInventoryLayout.CountItem(slots, outId));
        float ownedWidth = font.MeasureString(owned, TextLayoutOptions.Default, UiMetrics.BodyScale).Width;
        spriteBatch.DrawOutlinedString(font, owned, new Vector2(MathF.Floor(use.Right - ownedWidth), line), UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
        ColorRgba station = recipe.Station != CraftingStation.None && inReach ? UiPalette.SuccessText : UiPalette.TextMuted;
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, GameText.Get(CraftingStationNames.Key(recipe.Station)), new Vector2(use.X, line), use.Width - ownedWidth - UiMetrics.Space1, station, UiPalette.TextOutline, UiMetrics.BodyScale);
    }

    private string Summary(IWorldInventoryView inventory, uint itemId)
    {
        (uint, ItemRules?, FoodCatalog?, int) key = (itemId, inventory.Items.Rules, inventory.Foods.Current, GameText.Current.Version);
        if (key != _summaryKey)
        {
            _summaryKey = key;
            _summary = ItemSummary.Of(inventory.Items, itemId, inventory.Foods);
        }

        return _summary;
    }
}
