// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Economy.Handover;

/// <summary>
/// Goods changing hands through a commit that may fail (ADR-182): what leaves a bag and a purse before it, what comes once
/// it is saved, and what goes back when it is not. It knows nothing of who asked for it.
/// </summary>
public sealed record GoodsHandover
{
    /// <summary>Gets the units that leave the bag.</summary>
    public IReadOnlyList<LeavingUnits> Leaving { get; init; } = [];

    /// <summary>Gets the gold that leaves the purse, in the order it is spent.</summary>
    public IReadOnlyList<GoldPayment> Paid { get; init; } = [];

    /// <summary>Gets the stacks that come.</summary>
    public ItemSlot[] Coming { get; init; } = [];

    /// <summary>Gets the slot the coming stacks try first.</summary>
    public int ComingSlot { get; init; } = StackTransfer.AnySlot;

    /// <summary>Gets the gold that comes.</summary>
    public long ComingGold { get; init; }

    /// <summary>Gets why the coming gold comes, for the ledger.</summary>
    public CurrencyReason ComingReason { get; init; } = CurrencyReason.Refund;

    /// <summary>Gets whom the coming gold is from.</summary>
    public ulong CounterpartyId { get; init; }

    /// <summary>Gets all the gold that is paid.</summary>
    public long PaidGold
    {
        get
        {
            long sum = 0L;
            for (int i = 0; i < this.Paid.Count; i++)
            {
                sum += this.Paid[i].Amount;
            }

            return sum;
        }
    }

    /// <summary>
    /// Gets the gold the purse must keep room for until the outcome is known: what comes if it is saved, or what goes back
    /// if it is not.
    /// </summary>
    public long GoldRoom => this.ComingGold + this.PaidGold;

    /// <summary>Gets why <paramref name="bag"/> and <paramref name="purse"/> cannot make this handover, or null.</summary>
    public HandoverRefusal? Refuse(InventoryContainer bag, Wallet purse, ItemRules rules)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(purse);
        ArgumentNullException.ThrowIfNull(rules);
        for (int i = 0; i < this.Leaving.Count; i++)
        {
            (int slot, ItemSlot stack) = this.Leaving[i];
            ItemSlot held = bag.GetSlot(slot);
            if (held.IsEmpty || held.ItemId != stack.ItemId || held.Quantity < stack.Quantity)
            {
                return HandoverRefusal.SlotChanged;
            }
        }

        if (!this.Fits(bag, rules))
        {
            return HandoverRefusal.BagFull;
        }

        long left = purse.Gold;
        for (int i = 0; i < this.Paid.Count; i++)
        {
            if (this.Paid[i].Amount > left)
            {
                return HandoverRefusal.NotEnoughGold;
            }

            left -= this.Paid[i].Amount;
        }

        return purse.CanReceive(CurrencyKind.Gold, this.ComingGold) ? null : HandoverRefusal.PurseFull;
    }

    /// <summary>Takes what leaves out of the bag and the purse. Call only after <see cref="Refuse"/> said nothing.</summary>
    public void Take(InventoryContainer bag, Wallet purse, ulong tick)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(purse);
        for (int i = 0; i < this.Paid.Count; i++)
        {
            _ = purse.TrySpend(CurrencyKind.Gold, this.Paid[i].Amount, this.Paid[i].Reason, tick, this.Paid[i].CounterpartyId);
        }

        for (int i = 0; i < this.Leaving.Count; i++)
        {
            (int slot, ItemSlot stack) = this.Leaving[i];
            ItemSlot held = bag.GetSlot(slot);
            bag.SetSlot(slot, held.Quantity > stack.Quantity ? held with { Quantity = held.Quantity - stack.Quantity } : ItemSlot.Empty);
        }
    }

    /// <summary>Puts the coming stacks into <paramref name="bag"/>: the bag of the record that is saved.</summary>
    /// <returns><see langword="true"/> when every unit found a slot.</returns>
    public bool PutComing(InventoryContainer bag, ItemRules rules)
    {
        ArgumentNullException.ThrowIfNull(bag);
        ArgumentNullException.ThrowIfNull(rules);
        bool all = true;
        for (int i = 0; i < this.Coming.Length; i++)
        {
            if (!this.Coming[i].IsEmpty)
            {
                all &= StackTransfer.PutInBag(bag, in this.Coming[i], this.ComingSlot, rules.GetMaxStackSize((ushort)this.Coming[i].ItemId)) == 0;
            }
        }

        return all;
    }

    /// <summary>Gets what the character is given, the handover saved or not.</summary>
    public HandoverEnding Ending(bool committed)
    {
        if (committed)
        {
            int[] wanted = new int[this.Coming.Length];
            Array.Fill(wanted, this.ComingSlot);
            return new HandoverEnding(this.Coming, wanted, this.ComingGold, this.ComingReason, this.CounterpartyId);
        }

        ItemSlot[] stacks = new ItemSlot[this.Leaving.Count];
        int[] slots = new int[stacks.Length];
        for (int i = 0; i < stacks.Length; i++)
        {
            (slots[i], stacks[i]) = this.Leaving[i];
        }

        return new HandoverEnding(stacks, slots, this.PaidGold, CurrencyReason.Refund, 0UL);
    }

    // The whole of what comes must fit: the record that is saved holds all of it or the handover is refused.
    private bool Fits(InventoryContainer bag, ItemRules rules)
    {
        if (this.Coming.Length == 0)
        {
            return true;
        }

        InventoryContainer copy = new(bag.Capacity);
        ReadOnlySpan<ItemSlot> slots = bag.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            copy.SetSlot(i, slots[i]);
        }

        return this.PutComing(copy, rules);
    }
}
