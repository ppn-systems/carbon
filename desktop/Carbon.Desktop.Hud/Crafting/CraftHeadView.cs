// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Survival.Food;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The head of the chosen recipe: what it makes, how many are owned, the station, what it is good for and the pin.</summary>
internal sealed class CraftHeadView
{
    private readonly CraftingText _text = new();
    private (uint Item, ItemRules? Rules, FoodCatalog? Foods, int Language) _summaryKey;
    private string _summary = string.Empty;

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldReadModel world, in PlayerModalLayout layout, CraftRecipePane pane, CraftingRecipe recipe, Vector2? mouse, bool pointerDown)
    {
        RectangleF cell = GetOutputIconRect(in layout);
        ItemCell.Draw(spriteBatch, skin, in cell, OutputState(world, recipe) with { Hover = mouse is { } m && cell.Contains(m) });

        RectangleF pin = GetPinRect(in layout);
        UiButton.Draw(spriteBatch, skin, in pin, UiButtonKind.Secondary, UiButton.Resolve(in pin, mouse, pointerDown, pane.CanPin(recipe.Id)));
        if (pane.Marks.IsPinned(recipe.Id))
        {
            skin.DrawEdge(spriteBatch, in pin, UiSide.Bottom, 3f, UiPalette.Ember);
        }
    }

    public static void DrawGeometry(GeometryBatch batch, IWorldReadModel world, IVectorArtLibrary? art, in PlayerModalLayout layout, CraftingRecipe recipe, float time, GraphicsQuality quality) =>
        ItemCell.DrawIcon(batch, art, GetOutputIconRect(in layout), OutputState(world, recipe), time, quality);

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        ReadOnlySpan<ItemSlot> slots,
        in PlayerModalLayout layout,
        CraftRecipePane pane,
        CraftingRecipe recipe,
        Vector2? mouse,
        bool pointerDown)
    {
        this.DrawNames(spriteBatch, font, world, slots, in layout, recipe, pane.Outlook.InReach);
        RectangleF pin = GetPinRect(in layout);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get(pane.Marks.IsPinned(recipe.Id) ? "craft.unpin" : "craft.pin"), in pin, UiButton.Resolve(in pin, mouse, pointerDown, pane.CanPin(recipe.Id)));
        _ = TwoLineText.Draw(spriteBatch, font, this.Summary(world, recipe.Output.ItemId), GetUseRect(in layout), UiPalette.TextPrimary);
    }

    private static ItemCellState OutputState(IWorldReadModel world, CraftingRecipe recipe) =>
        ItemCellState.OfStack(world.Items.Rules, recipe.Output.ItemId, recipe.Output.Quantity);

    private void DrawNames(SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, ReadOnlySpan<ItemSlot> slots, in PlayerModalLayout layout, CraftingRecipe recipe, bool inReach)
    {
        RectangleF cell = GetOutputIconRect(in layout);
        RectangleF pane = GetRightPaneRect(in layout);
        float left = cell.Right + UiMetrics.Space2;
        float wide = pane.Right - UiMetrics.CardInset - left;
        uint outId = recipe.Output.ItemId;
        UiText.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            _text.Title(world.Items.GetDisplayName(outId), recipe.Output.Quantity),
            new Vector2(left, cell.Y - 1f),
            GetPinRect(in layout).X - UiMetrics.Space2 - left,
            UiPalette.TextWarm,
            UiPalette.TextOutline,
            UiMetrics.TitleScale);
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, _text.Owned(PlayerInventoryLayout.CountItem(slots, outId)), new Vector2(left, cell.Y + 24f), wide, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
        ColorRgba station = recipe.Station == CraftingStation.None ? UiPalette.TextMuted : inReach ? UiPalette.SuccessText : UiPalette.DangerText;
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, _text.Station(recipe.Station, inReach), new Vector2(left, cell.Y + 42f), wide, station, UiPalette.TextOutline, UiMetrics.BodyScale);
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
