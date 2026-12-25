// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The compact tracker of the pinned recipes under the quest card: the station and fee, and one row of cells with each
/// ingredient's icon over what the player has and needs of it; a hovered cell says the ingredient's name. It reads the bag every frame but works out its text, and whether a recipe became craftable, only when an
/// item, its count or upgrade level, the gold, the pins, the tables, the language or the bag's sync state changed.
/// </summary>
internal sealed class PinnedTrackerWidget(CharacterMarks marks)
{
    private const float Width = HudColumnLayout.ColumnWidth;

    /// <summary>The size of a card's lines.</summary>
    internal const float TextScale = 0.82f;

    /// <summary>The room of a card's lines.</summary>
    internal const float TextWidth = Width - 20f;

    private const float LineHeight = 17f;
    private const float Side = 10f;

    /// <summary>The most cells a recipe's row has.</summary>
    internal const int MaxCells = 6;

    /// <summary>The side of an ingredient's icon.</summary>
    internal const float IconSize = 20f;

    /// <summary>The width of one cell: <see cref="MaxCells"/> of them fill the card's lines.</summary>
    internal static readonly float CellPitch = MathF.Floor(TextWidth / MaxCells);

    private const float CountHeight = 13f;
    private const float RowHeight = IconSize + CountHeight + 3f;
    private const float TooltipHeight = 22f;
    private const float TooltipGap = 8f;

    /// <summary>Space above the first recipe and under the last one.</summary>
    internal const float Padding = 6f;

    /// <summary>Height of a recipe that shows its title line only.</summary>
    internal const float TitleHeight = LineHeight + 4f;

    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private readonly Card[] _cards = CreateCards();
    private (long Gold, int Marks, ItemRules? Rules, int Language, bool Synced) _key;
    private int _count;
    private (int Pin, int Cell) _hover = (-1, -1);

    /// <summary>Gets how many pinned recipes are shown.</summary>
    internal int Count => _count;

    /// <summary>Gets what the shown recipe <paramref name="index"/> says: title, station and fee, then its cells.</summary>
    internal (string Title, string Meta, ReadOnlyMemory<PinnedIngredient> Ingredients, bool Ready) Lines(int index)
    {
        Card card = _cards[index];
        return (card.Title, card.Meta, card.Ingredients.AsMemory(0, card.IngredientCount), card.Ready);
    }

    /// <summary>Gets cell <paramref name="index"/> of a recipe whose first line starts at <paramref name="top"/>.</summary>
    internal static RectangleF CellRect(int viewportWidth, float top, int index)
    {
        float x = HudColumnLayout.GetCardRect(viewportWidth, top, 0f).X + Side;
        return new RectangleF(x + (index * CellPitch), top + (2f * LineHeight) + 1f, CellPitch, RowHeight - 1f);
    }

    /// <summary>Gets the scale a cell's count is written at: smaller only when the count is wider than its cell.</summary>
    internal static float CountScale(BitmapFont font, string count)
    {
        float width = font.MeasureString(count, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
        float room = CellPitch - 1f;
        return width <= room ? UiMetrics.CaptionScale : UiMetrics.CaptionScale * room / width;
    }

    /// <summary>
    /// Takes this frame's bag and gold. <paramref name="announce"/> receives one notice for each recipe that became
    /// craftable since the last change; a recipe already craftable when first seen is not announced.
    /// </summary>
    public void Step(IWorldReadModel world, ToastFeedWidget? announce)
    {
        ArgumentNullException.ThrowIfNull(world);
        // Read before the slots: a bag said to be synced is then copied whole.
        bool synced = world.IsInventoryLoaded;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        (long, int, ItemRules?, int, bool) key = (world.LocalPlayerGold, marks.Version, world.Items.Rules, GameText.Current.Version, synced);
        if (key == _key && SameStacks(slots, _slots))
        {
            return;
        }

        _key = key;
        slots.CopyTo(_slots);
        this.Rebuild(world, slots, synced, announce);
    }

    /// <summary>Gets the height of the recipe <paramref name="index"/> when it shows in full.</summary>
    internal float FullHeight(int index) => HeightOf(_cards[index]);

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, HudColumnFit fit, Vector2? mouse, int viewportWidth, float top)
    {
        _hover = (-1, -1);
        if (_count == 0 || fit.PinnedHeight <= 0f)
        {
            return;
        }

        RectangleF card = HudColumnLayout.GetCardRect(viewportWidth, top, fit.PinnedHeight);
        HudPlate.Draw(spriteBatch, skin, in card);
        float y = top + Padding;
        for (int i = 0; i < _count && fit.Pin(i) != HudPinShape.Hidden; i++)
        {
            float height = fit.Pin(i) == HudPinShape.Full ? HeightOf(_cards[i]) : TitleHeight;
            skin.DrawFill(spriteBatch, new RectangleF(card.X, y, HudPlate.EdgeWidth, height - 4f), _cards[i].Ready ? HudCardColors.Good : HudCardColors.Brass);
            if (fit.Pin(i) == HudPinShape.Full && mouse is { } at)
            {
                for (int k = 0; k < _cards[i].IngredientCount; k++)
                {
                    RectangleF cell = CellRect(viewportWidth, y, k);
                    if (cell.Contains(at))
                    {
                        _hover = (i, k);
                        skin.DrawFill(spriteBatch, in cell, UiPalette.SlotFill);
                        RectangleF tip = TooltipRect(font, _cards[i].Ingredients[k].Name, in card, in cell);
                        HudPlate.Draw(spriteBatch, skin, in tip);
                    }
                }
            }

            y += height;
        }
    }

    /// <summary>Draws the icons of the ingredients.</summary>
    public void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, HudColumnFit fit, int viewportWidth, float top, float time, GraphicsQuality quality)
    {
        if (art is null || _count == 0 || fit.PinnedHeight <= 0f)
        {
            return;
        }

        float y = top + Padding;
        for (int i = 0; i < _count && fit.Pin(i) != HudPinShape.Hidden; i++)
        {
            Card card = _cards[i];
            if (fit.Pin(i) == HudPinShape.Title)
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
                    GearIcon.Draw(batch, item, centre, IconSize, upgradeLevel: 0, glow: default, time, quality);
                }
            }

            y += HeightOf(card);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, HudColumnFit fit, int viewportWidth, float top)
    {
        float x = HudColumnLayout.GetCardRect(viewportWidth, top, 0f).X + Side;
        float width = TextWidth;
        float y = top + Padding;
        ColorRgba outline = UiPalette.TextOutline;
        for (int i = 0; i < _count && fit.Pin(i) != HudPinShape.Hidden; i++)
        {
            Card card = _cards[i];
            float titleWidth = fit.More > 0 && fit.NotePin == i ? width - HudColumnMoreNote.Room : width;
            UiText.DrawTruncatedOutlinedString(spriteBatch, font, card.Title, new Vector2(x, y), titleWidth, card.Ready ? HudCardColors.Good : HudCardColors.Brass, outline, TextScale);
            if (fit.Pin(i) == HudPinShape.Title)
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
                ColorRgba color = ingredient.Met ? HudCardColors.Good : UiPalette.TextPrimary;
                DrawCount(spriteBatch, font, ingredient.Count, in cell, down, color);
                if (ingredient.Under.Length > 0)
                {
                    DrawCount(spriteBatch, font, ingredient.Under, in cell, down + CountHeight, color);
                }
            }

            if (_hover.Pin == i && _hover.Cell < card.IngredientCount)
            {
                RectangleF cell = CellRect(viewportWidth, y, _hover.Cell);
                RectangleF column = HudColumnLayout.GetCardRect(viewportWidth, top, 0f);
                RectangleF tip = TooltipRect(font, card.Ingredients[_hover.Cell].Name, in column, in cell);
                spriteBatch.DrawOutlinedString(font, card.Ingredients[_hover.Cell].Name, new Vector2(tip.X + 8f, tip.Y + 4f), UiPalette.TextPrimary, outline, 1, TextScale);
            }

            y += HeightOf(card);
        }
    }

    private static void DrawCount(SpriteBatch spriteBatch, BitmapFont font, string count, in RectangleF cell, float down, ColorRgba color)
    {
        float scale = CountScale(font, count);
        float width = font.MeasureString(count, TextLayoutOptions.Default, scale).Width;
        Vector2 at = new(MathF.Floor(cell.X + ((cell.Width - width) * 0.5f)), MathF.Floor(cell.Y + down));
        spriteBatch.DrawOutlinedString(font, count, at, color, UiPalette.TextOutline, 1, scale);
    }

    // Left of the column, level with the hovered cell: nothing of the column is under it.
    private static RectangleF TooltipRect(BitmapFont font, string name, in RectangleF card, in RectangleF cell)
    {
        TextMeasureOutcome size = font.MeasureString(name, TextLayoutOptions.Default, TextScale);
        float width = MathF.Ceiling(size.Width) + 16f;
        return new RectangleF(card.X - TooltipGap - width, cell.Y, width, MathF.Max(TooltipHeight, MathF.Ceiling(size.Height) + 8f));
    }

    private static float HeightOf(Card card) => (2f * LineHeight) + (card.IngredientCount > 0 ? RowHeight : 0f) + (IsStacked(card) ? CountHeight : 0f) + 4f;

    private static bool IsStacked(Card card)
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

    // Freshness and durability move all the time and change nothing the card says.
    private static bool SameStacks(ReadOnlySpan<ItemSlot> left, ReadOnlySpan<ItemSlot> right)
    {
        for (int i = 0; i < left.Length; i++)
        {
            if (left[i].ItemId != right[i].ItemId || left[i].Quantity != right[i].Quantity || left[i].UpgradeLevel != right[i].UpgradeLevel)
            {
                return false;
            }
        }

        return true;
    }

    private static Card[] CreateCards()
    {
        Card[] cards = new Card[CharacterMarks.MaxPins];
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i] = new Card();
        }

        return cards;
    }

    private void Rebuild(IWorldReadModel world, ReadOnlySpan<ItemSlot> slots, bool synced, ToastFeedWidget? announce)
    {
        // Until the whole bag has arrived, what it holds did not just become craftable.
        Span<(uint Recipe, bool Ready)> before = stackalloc (uint, bool)[CharacterMarks.MaxPins];
        int known = _count;
        for (int i = 0; i < known; i++)
        {
            before[i] = (_cards[i].Seen ? _cards[i].RecipeId : 0, _cards[i].Ready);
        }

        _count = 0;
        for (int p = 0; p < marks.Pins.Count && _count < _cards.Length; p++)
        {
            if (!world.Items.Rules.Recipes.TryGet((ushort)marks.Pins[p], out CraftingRecipe? recipe))
            {
                continue;
            }

            Card card = _cards[_count++];
            bool feeKnown = world.Items.TryGetCraftingFee(recipe, out long fee);
            string name = world.Items.GetDisplayName(recipe.Output.ItemId);
            card.RecipeId = recipe.Id;
            card.Seen = synced;
            card.Ready = CraftStock.CanCraft(storage: null, slots, recipe) && world.LocalPlayerGold >= fee;
            card.Title = card.Ready ? GameText.Format("craft.tracker_ready", new TextArg("item", name)) : name;
            string station = GameText.Get(CraftingStationNames.Key(recipe.Station));
            card.Meta = feeKnown && fee > 0 ? MetaLine(station, fee) : station;
            this.FillCells(card, world, slots, recipe);

            for (int i = 0; i < known && synced && card.Ready; i++)
            {
                if (before[i].Recipe == recipe.Id && !before[i].Ready)
                {
                    announce?.Push(GameText.Format("craft.pinned_ready", new TextArg("item", name)), NoticeTone.Success);
                }
            }
        }
    }

    // Every ingredient has a cell; past the last one the rest share it, so that none is left out unsaid.
    private void FillCells(Card card, IWorldReadModel world, ReadOnlySpan<ItemSlot> slots, CraftingRecipe recipe)
    {
        int total = recipe.Ingredients.Count;
        card.IngredientCount = Math.Min(total, MaxCells);
        int own = total > MaxCells ? MaxCells - 1 : total;
        for (int k = 0; k < own; k++)
        {
            card.Ingredients[k] = CellOf(world, slots, recipe.Ingredients[k]);
        }

        if (own == total)
        {
            return;
        }

        StringBuilder names = new();
        bool met = true;
        for (int k = own; k < total; k++)
        {
            PinnedIngredient rest = CellOf(world, slots, recipe.Ingredients[k]);
            _ = names.Append(k == own ? string.Empty : "\n").Append(rest.Name).Append(' ').Append(rest.Count).Append(rest.Under);
            met &= rest.Met;
        }

        card.Ingredients[own] = new PinnedIngredient(0, "+" + (total - own).ToString(CultureInfo.InvariantCulture), string.Empty, names.ToString(), met);
    }

    private static PinnedIngredient CellOf(IWorldReadModel world, ReadOnlySpan<ItemSlot> slots, RecipeIngredient ingredient)
    {
        int have = PlayerInventoryLayout.CountItem(slots, ingredient.ItemId);
        string count = GameText.Format("craft.ingredient_count", new TextArg("have", have), new TextArg("need", ingredient.Quantity));
        bool stacked = count.Length > PinnedIngredient.OneLine;
        return new PinnedIngredient(
            ingredient.ItemId,
            stacked ? have.ToString(CultureInfo.InvariantCulture) : count,
            stacked ? "/" + ingredient.Quantity.ToString(CultureInfo.InvariantCulture) : string.Empty,
            world.Items.GetDisplayName(ingredient.ItemId),
            have >= ingredient.Quantity);
    }

    /// <summary>Gets the line under a card's title: the station and the fee.</summary>
    internal static string MetaLine(string station, long fee) =>
        string.Create(CultureInfo.InvariantCulture, $"{station} · {GameText.Format("craft.fee", new TextArg("gold", fee))}");

    private sealed class Card
    {
        public uint RecipeId;
        public bool Seen;
        public bool Ready;
        public string Title = string.Empty;
        public string Meta = string.Empty;
        public int IngredientCount;
        public readonly PinnedIngredient[] Ingredients = new PinnedIngredient[MaxCells];
    }
}
