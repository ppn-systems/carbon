// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;

namespace Carbon.Application.World.Treasure.Maps;

/// <summary>Takes a map out of the bag once its treasure is hidden. Call under the world lock.</summary>
internal sealed class UsedMaps(BagReplicator replicator, ICharacterChanges characters)
{
    public bool TryTakeLocked(PlayerState state, uint itemId)
    {
        for (byte i = 0; i < state.Inventory.Capacity; i++)
        {
            if (state.Inventory.GetSlot(i).ItemId == itemId && state.Inventory.TryConsumeOne(i, out _))
            {
                replicator.StageSlot(state, i);
                characters.MarkDirty(state, inventoryChanged: true);
                return true;
            }
        }

        return false;
    }
}
