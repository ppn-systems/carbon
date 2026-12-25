// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items;
using Carbon.Economy.Trading;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>Whether an offer names what the player holds, and the offered lines when it does (ADR-059).</summary>
internal static class PlayerTradeOfferCheck
{
    /// <summary>Checks the gold against the wallet and every line against the bag slot it names.</summary>
    /// <param name="state">The offering player.</param>
    /// <param name="gold">Gold offered.</param>
    /// <param name="bagSlots">Bag slot per line.</param>
    /// <param name="itemIds">Expected item per line.</param>
    /// <param name="quantities">Units per line.</param>
    /// <param name="lines">At least <see cref="TradeAgreement.MaxLines"/>; receives one line per bag slot.</param>
    /// <returns>The first reason against the offer, or <see cref="PlayerTradeResult.None"/>.</returns>
    public static PlayerTradeResult Read(
        PlayerState state,
        long gold,
        ReadOnlySpan<ushort> bagSlots,
        ReadOnlySpan<ushort> itemIds,
        ReadOnlySpan<ushort> quantities,
        Span<PlayerTradeLine> lines)
    {
        int count = bagSlots.Length;
        if (count > TradeAgreement.MaxLines || itemIds.Length != count || quantities.Length != count || gold < 0 || gold > state.Wallet.Gold)
        {
            return gold > state.Wallet.Gold ? PlayerTradeResult.GoldLimit : PlayerTradeResult.Invalid;
        }

        InventoryContainer bag = state.Inventory;
        int bagCap = Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity);
        for (int i = 0; i < count; i++)
        {
            ushort slot = bagSlots[i];
            if (slot >= bagCap || quantities[i] == 0 || bagSlots[..i].Contains(slot))
            {
                return PlayerTradeResult.Invalid;
            }

            ItemSlot live = bag.GetSlot(slot);
            if (live.IsEmpty || live.ItemId != itemIds[i] || live.Quantity < quantities[i])
            {
                return PlayerTradeResult.OfferChanged;
            }

            // TODO(ADR-059 D7): refuse bound and quest items here once the item tables carry such a flag.
            lines[i] = new PlayerTradeLine(slot, live with { Quantity = quantities[i] });
        }

        return PlayerTradeResult.None;
    }
}
