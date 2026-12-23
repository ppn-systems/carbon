// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Currency;
using Carbon.Economy.Vendor;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;

namespace Carbon.Economy.Trading;

/// <summary>
/// Rolls a trader's stock for one restock epoch: a pure function of (secret trader stock key, trader key, epoch, profile,
/// style; ADR-026),
/// so the same epoch always yields the same stock and audits can replay it. Zero-allocation.
/// </summary>
public static class TraderStockRoller
{
    /// <summary>Rolls the stock of an epoch.</summary>
    /// <param name="profile">Trader profile.</param>
    /// <param name="stockKey">Secret trader stock key (server-only, never the world seed).</param>
    /// <param name="traderKey">Trader key.</param>
    /// <param name="epoch">Restock epoch.</param>
    /// <param name="style">Village style index.</param>
    /// <param name="destination">Receives at most <see cref="TraderProfile.Slots"/> slots.</param>
    /// <returns>Number of slots written (fewer when the style has fewer eligible entries).</returns>
    public static int Roll(TraderProfile profile, in GameplayKey stockKey, ulong traderKey, long epoch, byte style, Span<TraderStockSlot> destination)
    {
        ArgumentNullException.ThrowIfNull(profile);
        int entryCount = profile.Entries.Count;
        Span<bool> used = entryCount <= 64 ? stackalloc bool[64] : new bool[entryCount];
        used = used[..entryCount];
        used.Clear();
        int total = 0;
        for (int i = 0; i < entryCount; i++)
        {
            if (profile.Entries[i].AppliesTo(style))
            {
                total += profile.Entries[i].Weight;
            }
            else
            {
                used[i] = true;
            }
        }

        DeterministicRandom random = stockKey.CreateRandom(GameplayDomain.TraderStock, traderKey, (ulong)epoch);
        int count = 0;
        int want = Math.Min(profile.Slots, destination.Length);
        for (int i = 0; i < entryCount && count < want; i++)
        {
            TraderStockEntry entry = profile.Entries[i];
            if (entry.Guaranteed && !used[i])
            {
                used[i] = true;
                total -= entry.Weight;
                destination[count++] = new TraderStockSlot(entry.ItemId, random.NextInt(entry.MinQuantity, entry.MaxQuantity + 1), profile.PriceMarkupPercent, entry.DiamondPrice);
            }
        }

        while (count < want && total > 0)
        {
            int roll = random.NextInt(0, total);
            for (int i = 0; i < entryCount; i++)
            {
                if (used[i])
                {
                    continue;
                }

                TraderStockEntry entry = profile.Entries[i];
                roll -= entry.Weight;
                if (roll < 0)
                {
                    used[i] = true;
                    total -= entry.Weight;
                    int quantity = random.NextInt(entry.MinQuantity, entry.MaxQuantity + 1);
                    int offset = profile.PriceMarkupPercent + random.NextInt(-profile.PriceVariancePercent, profile.PriceVariancePercent + 1);
                    destination[count++] = new TraderStockSlot(entry.ItemId, quantity, offset, entry.DiamondPrice);
                    break;
                }
            }
        }

        return count;
    }

    /// <summary>
    /// Gets the unit price of a rolled slot for a buyer: for Gold, list price shifted by the slot offset;
    /// for Diamond traders (ADR-080), the item's raw Diamond value.
    /// </summary>
    public static long UnitPrice(PriceBook prices, in TraderStockSlot slot, int buyerLevel, CurrencyKind currency = CurrencyKind.Gold)
    {
        ArgumentNullException.ThrowIfNull(prices);
        if (currency == CurrencyKind.Diamond)
        {
            if (slot.DiamondPrice > 0L)
            {
                return slot.DiamondPrice;
            }

            return prices.Items.TryGet(slot.ItemId, out ItemCatalogEntry? item) ? Math.Max(1L, item.BasePrice) : 1L;
        }

        long list = prices.GetListPrice(slot.ItemId, buyerLevel);
        long price = (long)Math.Ceiling(list * (100 + slot.PriceOffsetPercent) / 100.0);
        return Math.Max(Math.Max(1, price), prices.GetMaxSellPrice(slot.ItemId) + 1);
    }
}
