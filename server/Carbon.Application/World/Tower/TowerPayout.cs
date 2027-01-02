// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Players.Ports;
using Carbon.Economy.Currency;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Tower;

/// <summary>
/// What waits into the bag and the purse, as far as both have room; money is taken whole or not at all (ADR-120). Call
/// under the world lock.
/// </summary>
internal sealed class TowerPayout(WorldTables tables, RewardDelivery delivery, ICharacterChanges characters, BagLocks bags)
{
    /// <summary>Whether a frozen bag keeps the player from being given anything, or from starting a run.</summary>
    public bool IsLocked(ulong connectionId) => bags.IsBagLocked(connectionId);

    /// <summary>Hands over what fits and returns the rest.</summary>
    public TowerProgressRecord Pay(ulong connectionId, PlayerState state, TowerProgressRecord owed)
    {
        if (this.IsLocked(connectionId))
        {
            return owed;
        }

        IReadOnlyList<TowerHolding> items = owed.WaitingItems ?? [];
        List<TowerHolding> rest = [];
        if (items.Count > 0)
        {
            ItemSlot[] stacks = new ItemSlot[items.Count];
            ItemSlot[] left = new ItemSlot[items.Count];
            for (int i = 0; i < stacks.Length; i++)
            {
                stacks[i] = tables.ItemRules.FreshStack(items[i].ItemId, items[i].Count);
            }

            if (delivery.GiveWhatFits(state, stacks, left) > 0)
            {
                characters.MarkDirty(state, inventoryChanged: true);
            }

            for (int i = 0; i < left.Length; i++)
            {
                if (!left[i].IsEmpty)
                {
                    rest.Add(new TowerHolding(left[i].ItemId, left[i].Quantity));
                }
            }
        }

        long gold = owed.WaitingGold;
        if (gold > 0L && delivery.TryPay(state, gold, 0L, CurrencyReason.Tower))
        {
            state.IsPersistenceDirty = true;
            gold = 0L;
        }

        return new TowerProgressRecord(owed.HighestFloor, gold, rest);
    }
}
