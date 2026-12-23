// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Immutable;
using Carbon.Contracts.Common;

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
