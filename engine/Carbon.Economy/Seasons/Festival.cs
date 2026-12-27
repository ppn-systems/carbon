// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Immutable;
using Carbon.Contracts.Common.Seasons;
using Carbon.Data.Registry;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Economy.Seasons;

/// <summary>One season's goods, costume and decorations.</summary>
public sealed class Festival
{
    internal Festival(
        SeasonKind season,
        uint tokenItemId,
        ushort costumeMonster,
        ImmutableArray<FestivalOffer> offers,
        ImmutableArray<FestivalDecorationEntry> decorations)
    {
        this.Season = season;
        this.TokenItemId = tokenItemId;
        this.CostumeMonster = costumeMonster;
        this.Offers = offers;
        this.Decorations = decorations;
    }

    /// <summary>Gets the season.</summary>
    public SeasonKind Season { get; }

    /// <summary>Gets the item id of the season's token.</summary>
    public uint TokenItemId { get; }

    /// <summary>Gets the monster archetype that wears the costume.</summary>
    public ushort CostumeMonster { get; }

    /// <summary>Gets the offers.</summary>
    public ImmutableArray<FestivalOffer> Offers { get; }

    /// <summary>Gets the Skyhaven decorations.</summary>
    public ImmutableArray<FestivalDecorationEntry> Decorations { get; }

    /// <summary>
    /// Trades tokens for <paramref name="quantity"/> of an offer on a copy of a bag, all or nothing (ADR-109 D3).
    /// </summary>
    /// <param name="bag">The bag as it is. It is not changed.</param>
    /// <param name="offer">What is bought, and its price in tokens.</param>
    /// <param name="quantity">How many of it.</param>
    /// <param name="items">The items, for how high each stacks.</param>
    /// <param name="after">The bag after the trade, to be taken over only when the trade succeeds.</param>
    /// <returns><see langword="false"/> when the tokens do not suffice or the goods find no room.</returns>
    public bool TryTrade(
        ReadOnlySpan<ItemSlot> bag,
        in FestivalOffer offer,
        ushort quantity,
        DefinitionRegistry<uint, ItemArchetype> items,
        out InventoryContainer after)
    {
        after = new InventoryContainer(bag.Length);
        for (int i = 0; i < bag.Length; i++)
        {
            after.SetSlot(i, bag[i]);
        }

        int price = offer.Tokens * quantity;
        return after.TryRemove(this.TokenItemId, price) == price &&
            after.TryAdd(new ItemSlot(offer.ItemId, quantity), items) == 0;
    }

    /// <summary>Finds the offer of an item.</summary>
    public bool TryGetOffer(uint itemId, out FestivalOffer offer)
    {
        foreach (FestivalOffer candidate in this.Offers.AsSpan())
        {
            if (candidate.ItemId == itemId)
            {
                offer = candidate;
                return true;
            }
        }

        offer = default;
        return false;
    }
}
