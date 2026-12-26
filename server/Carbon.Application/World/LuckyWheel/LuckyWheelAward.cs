// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Economy.Currency;
using Carbon.Economy.LuckyWheel;
using Carbon.Items.Containers;

namespace Carbon.Application.World.LuckyWheel;

/// <summary>
/// Gives an accepted spin to its player: the bag, the purse and what the player is told of both. Called under the world lock.
/// </summary>
internal sealed class LuckyWheelAward(BagReplicator replicator, ICharacterChanges characters, IWorldClock clock)
{
    /// <summary>Commits the draft of the bag, credits the money and stages the messages.</summary>
    public void ApplyLocked(PlayerState state, in InventoryDraft bag, in LuckyWheelOutcome outcome)
    {
        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);
        bag.CommitTo(state.Inventory);

        bool walletChanged = this.Credit(state, CurrencyKind.Gold, outcome.Gold);
        walletChanged |= this.Credit(state, CurrencyKind.Diamond, outcome.Diamonds);

        characters.MarkDirty(state, inventoryChanged: replicator.Stage(state, before) > 0);
        if (walletChanged)
        {
            state.IsPersistenceDirty = true;
            replicator.StageWallet(state);
        }
    }

    private bool Credit(PlayerState state, CurrencyKind currency, long amount)
    {
        if (amount <= 0L)
        {
            return false;
        }

        _ = state.Wallet.TryCredit(currency, amount, CurrencyReason.LuckyWheel, clock.CurrentTick);
        return true;
    }
}
