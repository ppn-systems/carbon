// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Currency;
using Carbon.Items.Containers;

namespace Carbon.Economy.Handover;

/// <summary>What a character is given once it is known whether the handover was saved.</summary>
/// <param name="Stacks">The stacks, each for its slot of <paramref name="Slots"/> while that is free.</param>
/// <param name="Slots">The preferred bag slots; a stack without one goes wherever it fits.</param>
/// <param name="Gold">The gold.</param>
/// <param name="Reason">Why, for the ledger.</param>
/// <param name="CounterpartyId">Whom the gold is from; 0 for nobody.</param>
public readonly record struct HandoverEnding(ItemSlot[] Stacks, int[] Slots, long Gold, CurrencyReason Reason, ulong CounterpartyId)
{
    /// <summary>Gets the preferred slot of the stack at <paramref name="index"/>.</summary>
    public int SlotOf(int index) => index < this.Slots.Length ? this.Slots[index] : StackTransfer.AnySlot;
}
