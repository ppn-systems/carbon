// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Inventory;

/// <summary>The look into a player's bag.</summary>
internal sealed class BagSnapshot(Lock gate, PlayerRegistry players)
{
    /// <summary>Fills <paramref name="output"/> with the slots that hold something; false when the player is not here.</summary>
    public bool TryRead(ulong connectionId, List<(ushort SlotIndex, ItemSlot Slot)> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        output.Clear();

        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return false;
            }

            ReadOnlySpan<ItemSlot> slots = state.Inventory.Slots;
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].IsEmpty)
                {
                    output.Add(((ushort)i, slots[i]));
                }
            }

            return true;
        }
    }
}
