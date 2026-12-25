// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.LuckyWheel;
using Carbon.Primitives.Random;

namespace Carbon.Economy.LuckyWheel;

/// <summary>
/// The payment of a spin (ADR-082), in two steps so that the caller can ask for the fortune teller between them:
/// <see cref="Quote"/> says whether there is a wheel and what the spins cost, <see cref="Pay"/> takes the tickets, draws
/// the wedges and puts the item prizes into a draft of the bag. Nothing but the draft changes: the caller commits it and
/// credits the money of an outcome that was not refused.
/// </summary>
public static class LuckyWheelPayment
{
    /// <summary>Prices <paramref name="spins"/> rolls of the wheel of <paramref name="items"/>.</summary>
    /// <param name="items">The item rules that hold the wheel.</param>
    /// <param name="odds">The server-only weights, or <see langword="null"/> where there are none.</param>
    /// <param name="spins">Rolls asked for.</param>
    /// <param name="quote">The priced spin when nothing is refused.</param>
    /// <returns><see cref="LuckyWheelRefusal.None"/>, or why there is nothing to pay for.</returns>
    public static LuckyWheelRefusal Quote(ItemRules items, LuckyWheelOddsTable? odds, byte spins, out LuckyWheelQuote quote)
    {
        ArgumentNullException.ThrowIfNull(items);
        quote = default;
        LuckyWheelTable table = items.LuckyWheel;
        if (!table.IsConfigured || odds is null || !odds.IsConfigured || odds.WedgeCount != table.Wedges.Length)
        {
            return LuckyWheelRefusal.NotConfigured;
        }

        if (!table.TryGetTicketCost(spins, out int ticketCost))
        {
            return LuckyWheelRefusal.InvalidSpinCount;
        }

        quote = new LuckyWheelQuote(items, odds, spins, ticketCost);
        return LuckyWheelRefusal.None;
    }

    /// <summary>
    /// Pays a quoted spin and draws it. The bag is asked before the purse, and both before the first roll, so every
    /// possible prize fits and no roll is repeated or spilled (ADR-026, ADR-082 D4).
    /// </summary>
    /// <param name="quote">A quote that <see cref="Quote"/> did not refuse.</param>
    /// <param name="bag">A draft of the bag slots; a refused spin may have taken its tickets, so it is then dropped.</param>
    /// <param name="purse">The player's money, read for the room left in it.</param>
    /// <param name="creative">Whether the player plays in Creative Mode, where a spin costs no ticket.</param>
    /// <param name="random">The stream of this spin, advanced once per roll.</param>
    /// <returns>The refusal, or the wedges and the money they won.</returns>
    public static LuckyWheelOutcome Pay(
        in LuckyWheelQuote quote,
        in InventoryDraft bag,
        Wallet purse,
        bool creative,
        ref DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(purse);
        ItemRules items = quote.Items;
        LuckyWheelTable table = items.LuckyWheel;
        LuckyWheelSpinCheck check = table.CheckSpin(in bag, quote.TicketCost, quote.Spins, creative);
        if (check == LuckyWheelSpinCheck.MissingTickets)
        {
            return LuckyWheelOutcome.Refused(LuckyWheelRefusal.MissingTickets);
        }

        if (check == LuckyWheelSpinCheck.BagFull)
        {
            return LuckyWheelOutcome.Refused(LuckyWheelRefusal.BagFull);
        }

        if (!HasRoom(purse, CurrencyKind.Gold, table.MaxGoldPerSpin, quote.Spins) ||
            !HasRoom(purse, CurrencyKind.Diamond, table.MaxDiamondsPerSpin, quote.Spins))
        {
            return LuckyWheelOutcome.Refused(LuckyWheelRefusal.WalletCapReached);
        }

        byte[] wedges = new byte[quote.Spins];
        long gold = 0L;
        long diamonds = 0L;
        for (int spin = 0; spin < wedges.Length; spin++)
        {
            LuckyWheelWedge wedge = LuckyWheelRoller.Roll(table, quote.Odds, ref random);
            wedges[spin] = wedge.Index;
            switch (wedge.RewardKind)
            {
                case LuckyWheelRewardKind.Item:
                    ItemSlot prize = items.FreshStack(wedge.ItemId, wedge.Amount);
                    _ = bag.Add(in prize, items.GetMaxStackSize(wedge.ItemId));
                    break;

                case LuckyWheelRewardKind.Gold:
                    gold += wedge.Amount;
                    break;

                case LuckyWheelRewardKind.Diamond:
                    diamonds += wedge.Amount;
                    break;

                default:
                    break;
            }
        }

        return new LuckyWheelOutcome(LuckyWheelRefusal.None, wedges, gold, diamonds);
    }

    private static bool HasRoom(Wallet purse, CurrencyKind currency, int largestPrize, int spins) =>
        largestPrize <= 0 || purse.CanReceive(currency, (long)largestPrize * spins);
}
