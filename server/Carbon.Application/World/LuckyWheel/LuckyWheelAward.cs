// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Economy.Currency;
using Carbon.Economy.LuckyWheel;
using Carbon.Items.Containers;

namespace Carbon.Application.World.LuckyWheel;

/// <summary>
/// Gives an accepted spin to its player: the bag, the purse and what the player is told of both. Called under the world lock.
/// </summary>
internal sealed class LuckyWheelAward(BagReplicator replicator, RewardDelivery delivery, ICharacterChanges characters)
{
    /// <summary>Commits the draft of the bag, credits the money and stages the messages.</summary>
    public void ApplyLocked(PlayerState state, in InventoryDraft bag, in LuckyWheelOutcome outcome)
    {
        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);
        bag.CommitTo(state.Inventory);

        characters.MarkDirty(state, inventoryChanged: replicator.Stage(state, before) > 0);

        // The quote asked the purse for room, so this pays.
        _ = delivery.TryPay(state, outcome.Gold, outcome.Diamonds, CurrencyReason.LuckyWheel);
        if (outcome.Gold > 0L || outcome.Diamonds > 0L)
        {
            state.IsPersistenceDirty = true;
        }
    }
}
