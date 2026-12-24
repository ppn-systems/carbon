// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Economy.Trading;

/// <summary>
/// The swap of a player trade (ADR-059): items first, gold last, all of it or nothing. The caller has checked that the
/// two sides may trade, and holds whatever keeps both bags and wallets still.
/// </summary>
public static class PlayerTradeExchange
{
    /// <summary>
    /// Re-checks both offers, both balances and both bags, then swaps everything at once. On any failure both bags are
    /// put back exactly as they were and every gold step taken is reversed.
    /// </summary>
    /// <param name="a">The first side.</param>
    /// <param name="b">The second side.</param>
    /// <param name="beforeA">At least the capacity of the first bag; receives it as it was once the checks passed.</param>
    /// <param name="beforeB">At least the capacity of the second bag; receives it as it was once the checks passed.</param>
    /// <param name="rules">Item rules (stack sizes).</param>
    /// <param name="tick">Current tick, for the ledger.</param>
    public static PlayerTradeExchangeResult Swap(
        in PlayerTradeExchangeSide a,
        in PlayerTradeExchangeSide b,
        Span<ItemSlot> beforeA,
        Span<ItemSlot> beforeB,
        ItemRules rules,
        ulong tick)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (!StillHolds(in a) || !StillHolds(in b))
        {
            return PlayerTradeExchangeResult.OfferChanged;
        }

        if (!GoldFits(a.Wallet, a.Gold, b.Gold) || !GoldFits(b.Wallet, b.Gold, a.Gold))
        {
            return PlayerTradeExchangeResult.GoldLimit;
        }

        a.Bag.Slots.CopyTo(beforeA);
        b.Bag.Slots.CopyTo(beforeB);

        // Take every offered unit out of its bag first, so a side can receive into the slots it gave away.
        Span<ItemSlot> movingA = stackalloc ItemSlot[a.Lines.Count];
        Span<ItemSlot> movingB = stackalloc ItemSlot[b.Lines.Count];
        TakeOffer(in a, movingA);
        TakeOffer(in b, movingB);

        PlayerTradeExchangeResult result = !GiveAll(b.Bag, movingA, rules) || !GiveAll(a.Bag, movingB, rules)
            ? PlayerTradeExchangeResult.NoSpace
            : TryTransferGold(in a, in b, tick) ? PlayerTradeExchangeResult.Done : PlayerTradeExchangeResult.GoldLimit;
        if (result != PlayerTradeExchangeResult.Done)
        {
            Restore(a.Bag, beforeA);
            Restore(b.Bag, beforeB);
        }

        return result;
    }

    /// <summary>
    /// Spends both sides, then credits both (<see cref="CurrencyReason.Trade"/>, each with the other side as
    /// counterparty). On a failed step, the steps already taken are reversed with <see cref="CurrencyReason.Refund"/> (a
    /// refund of a spend always fits under the cap, and taking back a credit is always affordable) and nothing has moved.
    /// </summary>
    internal static bool TryTransferGold(in PlayerTradeExchangeSide a, in PlayerTradeExchangeSide b, ulong tick)
    {
        Span<long> deltas = [-a.Gold, -b.Gold, b.Gold, a.Gold];
        int done = 0;
        for (; done < deltas.Length; done++)
        {
            bool first = (done & 1) == 0;
            Wallet wallet = first ? a.Wallet : b.Wallet;
            ulong counterparty = first ? b.OwnerId : a.OwnerId;
            long delta = deltas[done];
            bool ok = delta == 0 ||
                (delta < 0
                    ? wallet.TrySpend(CurrencyKind.Gold, -delta, CurrencyReason.Trade, tick, counterparty).IsOk
                    : wallet.TryCredit(CurrencyKind.Gold, delta, CurrencyReason.Trade, tick, counterparty).IsOk);
            if (!ok)
            {
                break;
            }
        }

        if (done == deltas.Length)
        {
            return true;
        }

        for (int i = done - 1; i >= 0; i--)
        {
            bool first = (i & 1) == 0;
            Wallet wallet = first ? a.Wallet : b.Wallet;
            ulong counterparty = first ? b.OwnerId : a.OwnerId;
            long delta = deltas[i];
            if (delta < 0)
            {
                _ = wallet.TryCredit(CurrencyKind.Gold, -delta, CurrencyReason.Refund, tick, counterparty);
            }
            else if (delta > 0)
            {
                _ = wallet.TrySpend(CurrencyKind.Gold, delta, CurrencyReason.Refund, tick, counterparty);
            }
        }

        return false;
    }

    private static bool StillHolds(in PlayerTradeExchangeSide side)
    {
        InventoryContainer bag = side.Bag;
        for (int i = 0; i < side.Lines.Count; i++)
        {
            PlayerTradeLine line = side.Lines[i];
            if (line.BagSlot >= bag.Capacity)
            {
                return false;
            }

            ItemSlot live = bag.GetSlot(line.BagSlot);
            ItemSlot offered = line.Item;
            if (live.IsEmpty ||
                live.ItemId != offered.ItemId ||
                live.InstanceId != offered.InstanceId ||
                live.UpgradeLevel != offered.UpgradeLevel ||
                live.Durability != offered.Durability ||
                live.Enchantments != offered.Enchantments ||
                live.Sockets != offered.Sockets ||
                live.Quantity < offered.Quantity)
            {
                return false;
            }
        }

        return true;
    }

    private static bool GoldFits(Wallet wallet, long gives, long receives) =>
        gives >= 0 && receives >= 0 && gives <= wallet.Gold && receives <= wallet.GoldCap - (wallet.Gold - gives);

    private static void Restore(InventoryContainer bag, ReadOnlySpan<ItemSlot> before)
    {
        for (int i = 0; i < bag.Capacity; i++)
        {
            bag.SetSlot(i, before[i]);
        }
    }

    private static void TakeOffer(in PlayerTradeExchangeSide side, Span<ItemSlot> moving)
    {
        for (int i = 0; i < side.Lines.Count; i++)
        {
            PlayerTradeLine line = side.Lines[i];
            ItemSlot live = side.Bag.GetSlot(line.BagSlot);
            int units = line.Item.Quantity;
            int left = live.Quantity - units;
            side.Bag.SetSlot(line.BagSlot, left > 0 ? live with { Quantity = left } : ItemSlot.Empty);

            // The live item (current freshness included) changes hands, with the offered count.
            moving[i] = live with { Quantity = units };
        }
    }

    private static bool GiveAll(InventoryContainer bag, ReadOnlySpan<ItemSlot> incoming, ItemRules rules)
    {
        for (int i = 0; i < incoming.Length; i++)
        {
            ItemSlot item = incoming[i];
            if (PlayerInventoryLayout.TryAddBagItem(bag, in item, rules.GetMaxStackSize(item.ItemId)) > 0)
            {
                return false;
            }
        }

        return true;
    }
}
