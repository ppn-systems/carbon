// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The cards of the pinned recipes. They read the bag every frame but work out their text, and whether a recipe became
/// craftable, only when an item, its count or upgrade level, the gold, the pins, the tables, the language or the bag's sync state changed.
/// </summary>
internal sealed class PinnedCards(CharacterMarks marks)
{
    /// <summary>The most cells a recipe's row has.</summary>
    internal const int MaxCells = 6;

    /// <summary>How long a line is lit when its recipe became ready.</summary>
    internal const float LitSeconds = 0.3f;

    private readonly ItemSlot[] _slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private readonly PinnedCard[] _cards = CreateCards();
    private (long Gold, int Marks, ItemRules? Rules, int Language, bool Synced) _key;
    private int _count;

    /// <summary>Gets how many pinned recipes are shown.</summary>
    internal int Count => _count;

    /// <summary>Gets what the shown recipe <paramref name="index"/> says: title, station and fee, then its cells.</summary>
    internal (string Title, string Meta, ReadOnlyMemory<PinnedIngredient> Ingredients, bool Ready) Lines(int index)
    {
        PinnedCard card = _cards[index];
        return (card.Title, card.Meta, card.Ingredients.AsMemory(0, card.IngredientCount), card.Ready);
    }

    /// <summary>Gets the card of the shown recipe <paramref name="index"/>.</summary>
    internal PinnedCard this[int index] => _cards[index];

    /// <summary>Lets the lit lines fade.</summary>
    public void Fade(float seconds)
    {
        for (int i = 0; i < _count; i++)
        {
            _cards[i].Lit = MathF.Max(0f, _cards[i].Lit - seconds);
        }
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

    private static PinnedCard[] CreateCards()
    {
        PinnedCard[] cards = new PinnedCard[CharacterMarks.MaxPins];
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i] = new PinnedCard();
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

            PinnedCard card = _cards[_count++];
            bool feeKnown = world.Items.TryGetCraftingFee(recipe, out long fee);
            string name = world.Items.GetDisplayName(recipe.Output.ItemId);
            if (card.RecipeId != recipe.Id)
            {
                card.Lit = 0f;
            }

            card.RecipeId = recipe.Id;
            card.Seen = synced;
            card.Ready = CraftStock.CanCraft(storage: null, slots, recipe) && world.LocalPlayerGold >= fee;
            card.Title = card.Ready ? GameText.Format("craft.tracker_ready", new TextArg("item", name)) : name;
            string station = GameText.Get(CraftingStationNames.Key(recipe.Station));
            card.Meta = feeKnown && fee > 0 ? MetaLine(station, fee) : station;
            FillCells(card, world, slots, recipe);

            for (int i = 0; i < known && synced && card.Ready; i++)
            {
                if (before[i].Recipe == recipe.Id && !before[i].Ready)
                {
                    card.Lit = LitSeconds;
                    announce?.Push(GameText.Format("craft.pinned_ready", new TextArg("item", name)), NoticeTone.Success);
                }
            }
        }
    }

    // Every ingredient has a cell; past the last one the rest share it, so that none is left out unsaid.
    private static void FillCells(PinnedCard card, IWorldReadModel world, ReadOnlySpan<ItemSlot> slots, CraftingRecipe recipe)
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

        card.Ingredients[own] = new PinnedIngredient(0, "+" + GameText.Numbers.Quantity(total - own), string.Empty, names.ToString(), met);
    }

    private static PinnedIngredient CellOf(IWorldReadModel world, ReadOnlySpan<ItemSlot> slots, RecipeIngredient ingredient)
    {
        int have = PlayerInventoryLayout.CountItem(slots, ingredient.ItemId);
        string count = GameText.Format("craft.ingredient_count", new TextArg("have", have), new TextArg("need", ingredient.Quantity));
        bool stacked = count.Length > PinnedIngredient.OneLine;
        return new PinnedIngredient(
            ingredient.ItemId,
            stacked ? GameText.Numbers.Quantity(have) : count,
            stacked ? "/" + GameText.Numbers.Quantity(ingredient.Quantity) : string.Empty,
            world.Items.GetDisplayName(ingredient.ItemId),
            have >= ingredient.Quantity);
    }

    /// <summary>Gets the line under a card's title: the station and the fee.</summary>
    internal static string MetaLine(string station, long fee) =>
        $"{station} · {GameText.Format("craft.fee", new TextArg("gold", fee))}";
}
