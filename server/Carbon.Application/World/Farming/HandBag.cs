// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Farming;

/// <summary>What the work of a hand changed in the bag, told to its player. Call under the world lock.</summary>
internal sealed class HandBag
{
    private readonly OutboundTickBuffer _outbound;
    private readonly ICharacterChanges _changes;
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _slots = new(8);

    public HandBag(OutboundTickBuffer outbound, ICharacterChanges changes)
    {
        _outbound = outbound;
        _changes = changes;
    }

    public void Stage(PlayerState state, ReadOnlySpan<ItemSlot> before)
    {
        _slots.Clear();
        InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _slots);
        for (int i = 0; i < _slots.Count; i++)
        {
            (ushort index, ItemSlot slot) = _slots[i];
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, index, slot));
        }

        _changes.MarkDirty(state, inventoryChanged: _slots.Count > 0);
    }
}
