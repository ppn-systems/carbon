// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players.Ports;
using Carbon.Economy.Currency;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Players.Economy;

/// <summary>
/// Hands a player what they have earned: items into the slots of the bag, never the worn ones, and money into the purse.
/// What happens with items that do not fit is the rule of the feature that pays. "Put" changes the bag and says nothing,
/// for a feature that tells the gift together with the rest of what the same act changed; "Give" puts and tells. The
/// mark for the save is the caller's. Call under the world lock. It allocates nothing.
/// </summary>
internal sealed class RewardDelivery(IBagUpdates replicator, WorldTables tables, IWorldClock clock)
{
    /// <summary>Whether all of <paramref name="stacks"/> fit in the bag together. Changes nothing.</summary>
    public bool CanTakeAll(PlayerState state, ReadOnlySpan<ItemSlot> stacks)
    {
        ArgumentNullException.ThrowIfNull(state);
        Span<ItemSlot> buffer = stackalloc ItemSlot[BagSlots(state)];
        InventoryDraft draft = InventoryDraft.Begin(state.Inventory, buffer, buffer.Length);
        return this.Fill(in draft, stacks);
    }

    /// <summary>Puts all of <paramref name="stacks"/> into the bag, or changes nothing.</summary>
    public bool TryPutAll(PlayerState state, ReadOnlySpan<ItemSlot> stacks)
    {
        ArgumentNullException.ThrowIfNull(state);
        Span<ItemSlot> buffer = stackalloc ItemSlot[BagSlots(state)];
        InventoryDraft draft = InventoryDraft.Begin(state.Inventory, buffer, buffer.Length);
        if (!this.Fill(in draft, stacks))
        {
            return false;
        }

        draft.CommitTo(state.Inventory);
        return true;
    }

    /// <summary><see cref="TryPutAll"/>, and tells the player the slots that changed.</summary>
    public bool TryGiveAll(PlayerState state, ReadOnlySpan<ItemSlot> stacks)
    {
        ArgumentNullException.ThrowIfNull(state);
        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);
        if (!this.TryPutAll(state, stacks))
        {
            return false;
        }

        _ = replicator.Stage(state, before);
        return true;
    }

    /// <summary>
    /// Takes one from the bag slot <paramref name="slot"/> and puts all of <paramref name="stacks"/> in as one change,
    /// or changes nothing; tells the player the slots that changed.
    /// </summary>
    public bool TryExchange(PlayerState state, int slot, ReadOnlySpan<ItemSlot> stacks)
    {
        ArgumentNullException.ThrowIfNull(state);
        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);
        Span<ItemSlot> buffer = stackalloc ItemSlot[BagSlots(state)];
        InventoryDraft draft = InventoryDraft.Begin(state.Inventory, buffer, buffer.Length);
        if ((uint)slot >= (uint)buffer.Length || draft.Slots[slot].IsEmpty)
        {
            return false;
        }

        ItemSlot held = draft.Slots[slot];
        draft.Set(slot, held with { Quantity = held.Quantity - 1 });
        if (!this.Fill(in draft, stacks))
        {
            return false;
        }

        draft.CommitTo(state.Inventory);
        _ = replicator.Stage(state, before);
        return true;
    }

    /// <summary><see cref="PutWhatFits"/>, and tells the player the slots that changed.</summary>
    /// <returns>How many slots changed.</returns>
    public int GiveWhatFits(PlayerState state, ReadOnlySpan<ItemSlot> stacks, Span<ItemSlot> rest)
    {
        ArgumentNullException.ThrowIfNull(state);
        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);
        this.PutWhatFits(state, stacks, rest);
        return replicator.Stage(state, before);
    }

    /// <summary>
    /// Credits both amounts and tells the balances, or changes nothing when the purse has no room for one (ADR-120: money
    /// of a reward is never dropped).
    /// </summary>
    public bool TryPay(PlayerState state, long gold, long diamonds, CurrencyReason reason)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!WalletRoom.Fits(state, gold, diamonds))
        {
            return false;
        }

        if (gold > 0L)
        {
            _ = state.Wallet.TryCredit(CurrencyKind.Gold, gold, reason, clock.CurrentTick);
        }

        if (diamonds > 0L)
        {
            _ = state.Wallet.TryCredit(CurrencyKind.Diamond, diamonds, reason, clock.CurrentTick);
        }

        if (gold > 0L || diamonds > 0L)
        {
            replicator.StageWallet(state);
        }

        return true;
    }

    private static int BagSlots(PlayerState state) => Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);

    /// <summary>
    /// Puts what fits of each of <paramref name="stacks"/> into the bag, in their order, and writes what is left of each
    /// into <paramref name="rest"/>: an empty slot where all of it went in.
    /// </summary>
    private void PutWhatFits(PlayerState state, ReadOnlySpan<ItemSlot> stacks, Span<ItemSlot> rest)
    {
        Span<ItemSlot> buffer = stackalloc ItemSlot[BagSlots(state)];
        InventoryDraft draft = InventoryDraft.Begin(state.Inventory, buffer, buffer.Length);
        for (int i = 0; i < stacks.Length; i++)
        {
            int left = stacks[i].IsEmpty ? 0 : draft.Add(in stacks[i], tables.ItemRules.GetMaxStackSize(stacks[i].ItemId));
            rest[i] = left > 0 ? stacks[i] with { Quantity = left } : ItemSlot.Empty;
        }

        draft.CommitTo(state.Inventory);
    }

    // Adds every stack to the draft; false at the first that does not fit.
    private bool Fill(in InventoryDraft draft, ReadOnlySpan<ItemSlot> stacks)
    {
        for (int i = 0; i < stacks.Length; i++)
        {
            if (!stacks[i].IsEmpty && draft.Add(in stacks[i], tables.ItemRules.GetMaxStackSize(stacks[i].ItemId)) != 0)
            {
                return false;
            }
        }

        return true;
    }
}
