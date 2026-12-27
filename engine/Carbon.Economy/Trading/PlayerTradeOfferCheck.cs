// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Exchange;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Economy.Trading;

/// <summary>Whether an offer names what a bag and a purse hold (ADR-059), for the server and the client.</summary>
public static class PlayerTradeOfferCheck
{
    /// <summary>Checks the gold against the purse and every line against the bag slot it names.</summary>
    /// <param name="bag">The slots of the offering player's bag.</param>
    /// <param name="purse">The gold in their purse.</param>
    /// <param name="gold">Gold offered.</param>
    /// <param name="offered">Per line: the bag slot, and an item naming the expected id and the offered units.</param>
    /// <param name="lines">
    /// Receives the lines as the bag holds them, with the offered units; at least <see cref="TradeAgreement.MaxLines"/>. May
    /// be <paramref name="offered"/> itself.
    /// </param>
    /// <returns>The first reason against the offer, or <see cref="PlayerTradeResult.None"/>.</returns>
    public static PlayerTradeResult Read(
        ReadOnlySpan<ItemSlot> bag, long purse, long gold, ReadOnlySpan<PlayerTradeLine> offered, Span<PlayerTradeLine> lines)
    {
        if (gold > purse)
        {
            return PlayerTradeResult.GoldLimit;
        }

        if (offered.Length > TradeAgreement.MaxLines || gold < 0)
        {
            return PlayerTradeResult.Invalid;
        }

        int bagCap = Math.Min(PlayerInventoryLayout.BagLimit, bag.Length);
        for (int i = 0; i < offered.Length; i++)
        {
            (ushort slot, ItemSlot expected) = offered[i];
            if (slot >= bagCap || expected.Quantity <= 0 || IsNamed(offered[..i], slot))
            {
                return PlayerTradeResult.Invalid;
            }

            ItemSlot live = bag[slot];
            if (live.IsEmpty || live.ItemId != expected.ItemId || live.Quantity < expected.Quantity)
            {
                return PlayerTradeResult.OfferChanged;
            }

            // TODO(ADR-059 D7): refuse bound and quest items here once the item tables carry such a flag.
            lines[i] = new PlayerTradeLine(slot, live with { Quantity = expected.Quantity });
        }

        return PlayerTradeResult.None;
    }

    private static bool IsNamed(ReadOnlySpan<PlayerTradeLine> lines, ushort slot)
    {
        foreach (PlayerTradeLine line in lines)
        {
            if (line.BagSlot == slot)
            {
                return true;
            }
        }

        return false;
    }
}
