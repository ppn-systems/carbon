// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Needs;

/// <summary>Ages the perishable food in every online player's bag (ADR-016). Call under the world lock.</summary>
internal sealed class BagSpoilage(PlayerRegistry players, NeedsService needs, BagReplicator replicator, ICharacterChanges characters)
{
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _spoiledSlotsScratch = new(8);

    /// <summary>
    /// Stacks that are first seen are stamped with the food's spoil time; spoiled stacks turn into their
    /// <c>spoilsInto</c> item. Only stamps and spoils are sent to the client (it counts down locally between them), so the
    /// steady state sends no packets.
    /// </summary>
    public void AdvanceLocked(float elapsedSeconds)
    {
        foreach (KeyValuePair<ulong, PlayerState> kvp in players)
        {
            PlayerState state = kvp.Value;
            _spoiledSlotsScratch.Clear();
            needs.AdvanceSpoilage(state.Inventory, elapsedSeconds, _spoiledSlotsScratch);
            for (int i = 0; i < _spoiledSlotsScratch.Count; i++)
            {
                replicator.StageSlot(state, _spoiledSlotsScratch[i].SlotIndex);
            }

            if (_spoiledSlotsScratch.Count > 0)
            {
                characters.MarkDirty(state, inventoryChanged: true);
            }
        }
    }
}
