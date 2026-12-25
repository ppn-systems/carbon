// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The compact tracker of the pinned recipes under the quest card: have and need of every ingredient, the fee and the
/// station. It reads the bag every frame but works out its text, and whether a recipe became craftable, only when an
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

    /// <summary>Space above the first recipe and under the last one.</summary>
    internal const float Padding = 6f;

    /// <summary>Height of a recipe that shows its title line only.</summary>
    internal const float TitleHeight = LineHeight + 4f;

    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private readonly Card[] _cards = CreateCards();
    private (long Gold, int Marks, ItemRules? Rules, int Language, bool Synced) _key;
    private int _count;

    /// <summary>Gets how many pinned recipes are shown.</summary>
    internal int Count => _count;

    /// <summary>Gets the lines of the shown recipe <paramref name="index"/>: title, station and fee, then ingredients.</summary>
    internal (string Title, string Meta, ReadOnlyMemory<string> Ingredients, bool Ready) Lines(int index)
    {
        Card card = _cards[index];
        return (card.Title, card.Meta, card.Ingredients.AsMemory(0, card.IngredientCount), card.Ready);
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

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, HudColumnFit fit, int viewportWidth, float top)
    {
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
            y += height;
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, HudColumnFit fit, int viewportWidth, float top)
    {
        float x = HudColumnLayout.GetCardRect(viewportWidth, top, 0f).X + 10f;
        float width = TextWidth;
        float column = MathF.Floor(width * 0.5f);
        float y = top + Padding;
        ColorRgba outline = UiPalette.TextOutline;
        for (int i = 0; i < _count && fit.Pin(i) != HudPinShape.Hidden; i++)
        {
            Card card = _cards[i];
            float titleWidth = fit.More > 0 && fit.NotePin == i ? width - HudColumnMoreNote.Room : width;
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, card.Title, new Vector2(x, y), titleWidth, card.Ready ? HudCardColors.Good : HudCardColors.Brass, outline, TextScale);
            if (fit.Pin(i) == HudPinShape.Title)
            {
                y += TitleHeight;
                continue;
            }

            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, card.Meta, new Vector2(x, y + LineHeight), width, UiPalette.TextMuted, outline, TextScale);
            for (int k = 0; k < card.IngredientCount; k++)
            {
                Vector2 at = new(x + ((k & 1) * column), y + ((2 + (k / 2)) * LineHeight));
                NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, card.Ingredients[k], at, column - 4f, card.Met[k] ? UiPalette.SuccessText : UiPalette.TextPrimary, outline, TextScale);
            }

            y += HeightOf(card);
        }
    }

    private static float HeightOf(Card card) => ((2 + ((card.IngredientCount + 1) / 2)) * LineHeight) + 4f;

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
            card.IngredientCount = Math.Min(recipe.Ingredients.Count, card.Ingredients.Length);
            for (int k = 0; k < card.IngredientCount; k++)
            {
                RecipeIngredient ingredient = recipe.Ingredients[k];
                int have = PlayerInventoryLayout.CountItem(slots, ingredient.ItemId);
                card.Met[k] = have >= ingredient.Quantity;
                card.Ingredients[k] = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{GameText.Format("craft.ingredient_count", new TextArg("have", have), new TextArg("need", ingredient.Quantity))} {world.Items.GetDisplayName(ingredient.ItemId)}");
            }

            for (int i = 0; i < known && synced && card.Ready; i++)
            {
                if (before[i].Recipe == recipe.Id && !before[i].Ready)
                {
                    announce?.Push(GameText.Format("craft.pinned_ready", new TextArg("item", name)), NoticeTone.Success);
                }
            }
        }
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
        public readonly string[] Ingredients = new string[12];
        public readonly bool[] Met = new bool[12];
    }
}
