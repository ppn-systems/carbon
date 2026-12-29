// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Carbon.Contracts.Items.Inventory;
using Carbon.Economy.Currency;
using Carbon.Items.Definitions;

namespace Carbon.Economy.Trading;

/// <summary>A kind of trader (<c>traders.json → profiles</c>): what it stocks, what it buys back, how prices vary and how often it restocks.</summary>
public sealed class TraderProfile
{
    /// <summary>Gets the stable id (<c>merchant</c>, <c>general</c>, <c>blacksmith</c>, <c>ore_broker</c>, <c>provisioner</c>).</summary>
    public required string Id { get; init; }

    /// <summary>Gets the number of stock slots rolled per restock.</summary>
    public required int Slots { get; init; }

    /// <summary>Gets the ± percent a stocked item's price may differ from its list price.</summary>
    public required int PriceVariancePercent { get; init; }

    /// <summary>Gets the percent added to the list price before the variance (0 for village traders; ADR-089 D4).</summary>
    public int PriceMarkupPercent { get; init; }

    /// <summary>Gets the restock period in seconds.</summary>
    public required int RestockSeconds { get; init; }

    /// <summary>Gets the most seconds a trader's restock is shifted by (deterministic per trader).</summary>
    public required int RestockJitterSeconds { get; init; }

    /// <summary>Gets the buyback ratio percentage applied when this trader buys items from players.</summary>
    public int BuyRatioPercent { get; init; } = 25;

    /// <summary>Gets the percentage paid for <see cref="PremiumItemIds"/> in place of <see cref="BuyRatioPercent"/>.</summary>
    public int PremiumBuyRatioPercent { get; init; }

    /// <summary>Gets the items this trader pays <see cref="PremiumBuyRatioPercent"/> for (ADR-210 D5).</summary>
    public FrozenSet<uint> PremiumItemIds { get; init; } = FrozenSet<uint>.Empty;

    /// <summary>Gets the percentage of its base price this trader pays for an item it takes.</summary>
    public int BuyRatioOf(uint itemId) => this.PremiumItemIds.Contains(itemId) ? this.PremiumBuyRatioPercent : this.BuyRatioPercent;

    /// <summary>Gets the currency used by this trader for purchases (Gold by default, Diamond for the Tome Shop; ADR-080).</summary>
    public CurrencyKind Currency { get; init; } = CurrencyKind.Gold;

    /// <summary>Gets the items it may stock.</summary>
    public required ReadOnlyCollection<TraderStockEntry> Entries { get; init; }

    /// <summary>Gets the item categories accepted for buyback (empty when all non-excluded items are accepted).</summary>
    public FrozenSet<ItemCategory> AcceptCategories { get; init; } = FrozenSet<ItemCategory>.Empty;

    /// <summary>Gets the item tags accepted for buyback (case-insensitive).</summary>
    public FrozenSet<string> AcceptTags { get; init; } = FrozenSet<string>.Empty;

    /// <summary>Gets the item tags excluded from buyback (case-insensitive).</summary>
    public FrozenSet<string> ExcludeTags { get; init; } = FrozenSet<string>.Empty;

    /// <summary>Gets the specific item ids accepted for buyback.</summary>
    public FrozenSet<uint> AcceptItemIds { get; init; } = FrozenSet<uint>.Empty;

    /// <summary>Gets the specific item ids excluded from buyback.</summary>
    public FrozenSet<uint> ExcludeItemIds { get; init; } = FrozenSet<uint>.Empty;

    /// <summary>Determines whether this trader buys back <paramref name="item"/>.</summary>
    /// <param name="item">Item catalog definition.</param>
    /// <returns><see langword="true"/> when accepted and not excluded; otherwise <see langword="false"/>.</returns>
    public bool AcceptsItem(ItemCatalogEntry item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (this.BuyRatioPercent <= 0 || this.IsExcluded(item))
        {
            return false;
        }

        if (this.AcceptCategories.Count == 0 && this.AcceptItemIds.Count == 0 && this.AcceptTags.Count == 0)
        {
            return true;
        }

        return this.AcceptCategories.Contains(item.Category)
            || this.AcceptItemIds.Contains(item.Id)
            || HasAnyTag(item.Tags, this.AcceptTags);
    }

    private bool IsExcluded(ItemCatalogEntry item) =>
        this.ExcludeItemIds.Contains(item.Id) || HasAnyTag(item.Tags, this.ExcludeTags);

    private static bool HasAnyTag(IReadOnlyList<string> itemTags, FrozenSet<string> targetTags)
    {
        if (targetTags.Count == 0 || itemTags.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < itemTags.Count; i++)
        {
            if (targetTags.Contains(itemTags[i]))
            {
                return true;
            }
        }

        return false;
    }
}
