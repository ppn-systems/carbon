// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Ui.Skin;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Interface;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Crafting.Recipes;

/// <summary>
/// Draws <see cref="PinnedCards"/> as the compact tracker of the pinned recipes under the quest card: the station and fee, and one row of cells with each
/// ingredient's icon over what the player has and needs of it; a hovered cell says the ingredient's name.
/// </summary>
internal sealed class PinnedTrackerWidget(PinnedCards cards)
{
    private const float Width = RightColumnLayout.ColumnWidth;

    /// <summary>The size of a card's lines.</summary>
    internal const float TextScale = 0.82f;

    /// <summary>The room of a card's lines.</summary>
    internal const float TextWidth = Width - 20f;

    private const float LineHeight = RightColumnLayout.PinLineHeight;
    private const float Side = 10f;
    private const float LitPeak = 90f;
    private const float FlashShare = 0.35f;

    /// <summary>The side of an ingredient's icon.</summary>
    internal const float IconSize = 20f;

    /// <summary>The width of one cell: <see cref="PinnedCards.MaxCells"/> of them fill the card's lines.</summary>
    internal static readonly float CellPitch = MathF.Floor(TextWidth / PinnedCards.MaxCells);

    private const float CountHeight = 13f;
    private const float RowHeight = IconSize + CountHeight + 3f;
    private const float TooltipHeight = 22f;
    private const float TooltipGap = 8f;

    /// <summary>Space above the first recipe and under the last one.</summary>
    internal const float Padding = RightColumnLayout.PinPadding;

    /// <summary>Height of a recipe that shows its title line only.</summary>
    internal const float TitleHeight = RightColumnLayout.PinTitleHeight;

    private (int Pin, int Cell) _hover = (-1, -1);

    /// <summary>Gets cell <paramref name="index"/> of a recipe whose first line starts at <paramref name="top"/>.</summary>
    internal static RectangleF CellRect(int viewportWidth, float top, int index)
    {
        float x = RightColumnLayout.GetCardRect(viewportWidth, top, 0f).X + Side;
        return new RectangleF(x + (index * CellPitch), top + (2f * LineHeight) + 1f, CellPitch, RowHeight - 1f);
    }

    /// <summary>Gets the scale a cell's count is written at: smaller only when the count is wider than its cell.</summary>
    internal static float CountScale(BitmapFont font, string count)
    {
        float width = font.MeasureString(count, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
        float room = CellPitch - 1f;
        return width <= room ? UiMetrics.CaptionScale : UiMetrics.CaptionScale * room / width;
    }

    /// <summary>Gets the height of the recipe <paramref name="index"/> when it shows in full.</summary>
    internal float FullHeight(int index) => HeightOf(cards[index]);

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, RightColumnFit fit, Vector2? mouse, int viewportWidth, float top, bool reduceFlashes = false)
    {
        _hover = (-1, -1);
        if (cards.Count == 0 || fit.PinnedHeight <= 0f)
        {
            return;
        }

        RectangleF card = RightColumnLayout.GetCardRect(viewportWidth, top, fit.PinnedHeight);
        HudPlate.Draw(spriteBatch, skin, in card);
        float y = top + Padding;
        for (int i = 0; i < cards.Count && fit.Pin(i) != PinnedRecipeShape.Hidden; i++)
        {
            float height = fit.Pin(i) == PinnedRecipeShape.Full ? HeightOf(cards[i]) : TitleHeight;
            if (cards[i].Lit > 0f)
            {
                skin.DrawFill(spriteBatch, new RectangleF(card.X, y, card.Width, LineHeight), CardColors.Good.WithAlpha(LitAlpha(cards[i].Lit, reduceFlashes)));
            }

            skin.DrawFill(spriteBatch, new RectangleF(card.X, y, HudPlate.EdgeWidth, height - 4f), cards[i].Ready ? CardColors.Good : CardColors.Brass);
            if (fit.Pin(i) == PinnedRecipeShape.Full && mouse is { } at)
            {
                for (int k = 0; k < cards[i].IngredientCount; k++)
                {
                    RectangleF cell = CellRect(viewportWidth, y, k);
                    if (cell.Contains(at))
                    {
                        _hover = (i, k);
                        skin.DrawFill(spriteBatch, in cell, UiPalette.SlotFill);
                        RectangleF tip = TooltipRect(font, cards[i].Ingredients[k].Name, in card, in cell);
                        HudPlate.Draw(spriteBatch, skin, in tip);
                    }
                }
            }

            y += height;
        }
    }

    /// <summary>Draws the icons of the ingredients.</summary>
    public void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, RightColumnFit fit, int viewportWidth, float top, float time, GraphicsQuality quality)
    {
        if (art is null || cards.Count == 0 || fit.PinnedHeight <= 0f)
        {
            return;
        }

        float y = top + Padding;
        for (int i = 0; i < cards.Count && fit.Pin(i) != PinnedRecipeShape.Hidden; i++)
        {
            PinnedCard card = cards[i];
            if (fit.Pin(i) == PinnedRecipeShape.Title)
            {
                y += TitleHeight;
                continue;
            }

            for (int k = 0; k < card.IngredientCount; k++)
            {
                if (art.TryGetItem(card.Ingredients[k].ItemId, out CompiledItemVectorArt? item))
                {
                    RectangleF cell = CellRect(viewportWidth, y, k);
                    Vector2 centre = new(cell.X + MathF.Floor(cell.Width * 0.5f), cell.Y + (IconSize * 0.5f));
                    InterfaceArt.Gear(batch, item, centre, IconSize, upgradeLevel: 0, glow: default, time, quality);
                }
            }

            y += HeightOf(card);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, RightColumnFit fit, int viewportWidth, float top)
    {
        float x = RightColumnLayout.GetCardRect(viewportWidth, top, 0f).X + Side;
        float width = TextWidth;
        float y = top + Padding;
        ColorRgba outline = UiPalette.TextOutline;
        for (int i = 0; i < cards.Count && fit.Pin(i) != PinnedRecipeShape.Hidden; i++)
        {
            PinnedCard card = cards[i];
            float titleWidth = fit.More > 0 && fit.NotePin == i ? width - RightColumnMoreNote.Room : width;
            UiText.DrawTruncatedOutlinedString(spriteBatch, font, card.Title, new Vector2(x, y), titleWidth, card.Ready ? CardColors.Good : CardColors.Brass, outline, TextScale);
            if (fit.Pin(i) == PinnedRecipeShape.Title)
            {
                y += TitleHeight;
                continue;
            }

            UiText.DrawTruncatedOutlinedString(spriteBatch, font, card.Meta, new Vector2(x, y + LineHeight), width, UiPalette.TextMuted, outline, TextScale);
            for (int k = 0; k < card.IngredientCount; k++)
            {
                PinnedIngredient ingredient = card.Ingredients[k];
                RectangleF cell = CellRect(viewportWidth, y, k);
                // The cell of the rest has no icon: its number stands where one would.
                float down = ingredient.ItemId == 0 ? (IconSize - CountHeight) * 0.5f : IconSize + 1f;
                ColorRgba color = ingredient.Met ? CardColors.Good : UiPalette.TextPrimary;
                DrawCount(spriteBatch, font, ingredient.Count, in cell, down, color);
                if (ingredient.Under.Length > 0)
                {
                    DrawCount(spriteBatch, font, ingredient.Under, in cell, down + CountHeight, color);
                }
            }

            if (_hover.Pin == i && _hover.Cell < card.IngredientCount)
            {
                RectangleF cell = CellRect(viewportWidth, y, _hover.Cell);
                RectangleF column = RightColumnLayout.GetCardRect(viewportWidth, top, 0f);
                RectangleF tip = TooltipRect(font, card.Ingredients[_hover.Cell].Name, in column, in cell);
                spriteBatch.DrawOutlinedString(font, card.Ingredients[_hover.Cell].Name, new Vector2(tip.X + 8f, tip.Y + 4f), UiPalette.TextPrimary, outline, TextScale);
            }

            y += HeightOf(card);
        }
    }

    /// <summary>Gets how strong the light of a line is with <paramref name="lit"/> seconds left.</summary>
    internal static byte LitAlpha(float lit, bool reduceFlashes) => (byte)(LitPeak * (lit / PinnedCards.LitSeconds) * (reduceFlashes ? FlashShare : 1f));

    private static void DrawCount(SpriteBatch spriteBatch, BitmapFont font, string count, in RectangleF cell, float down, ColorRgba color)
    {
        float scale = CountScale(font, count);
        float width = font.MeasureString(count, TextLayoutOptions.Default, scale).Width;
        Vector2 at = new(MathF.Floor(cell.X + ((cell.Width - width) * 0.5f)), MathF.Floor(cell.Y + down));
        spriteBatch.DrawOutlinedString(font, count, at, color, UiPalette.TextOutline, scale);
    }

    // Left of the column, level with the hovered cell: nothing of the column is under it.
    private static RectangleF TooltipRect(BitmapFont font, string name, in RectangleF card, in RectangleF cell)
    {
        TextMeasureOutcome size = font.MeasureString(name, TextLayoutOptions.Default, TextScale);
        float width = MathF.Ceiling(size.Width) + 16f;
        return new RectangleF(card.X - TooltipGap - width, cell.Y, width, MathF.Max(TooltipHeight, MathF.Ceiling(size.Height) + 8f));
    }

    private static float HeightOf(PinnedCard card) => (2f * LineHeight) + (card.IngredientCount > 0 ? RowHeight : 0f) + (IsStacked(card) ? CountHeight : 0f) + 4f;

    private static bool IsStacked(PinnedCard card)
    {
        for (int k = 0; k < card.IngredientCount; k++)
        {
            if (card.Ingredients[k].Under.Length > 0)
            {
                return true;
            }
        }

        return false;
    }
}
