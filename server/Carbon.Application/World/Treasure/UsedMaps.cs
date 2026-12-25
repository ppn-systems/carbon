// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Treasure;

/// <summary>Takes a map out of the bag once its treasure is hidden. Call under the world lock.</summary>
internal sealed class UsedMaps(OutboundTickBuffer outbound, ICharacterChanges characters)
{
    public bool TryTakeLocked(PlayerState state, uint itemId)
    {
        for (byte i = 0; i < state.Inventory.Capacity; i++)
        {
            if (state.Inventory.GetSlot(i).ItemId == itemId && state.Inventory.TryConsumeOne(i, out ItemSlot updated))
            {
                outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, i, updated));
                characters.MarkDirty(state, inventoryChanged: true);
                return true;
            }
        }

        return false;
    }
}
