// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Core;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Progression;

/// <summary>The elixirs that pay for a reset (ADR-081): which one a character gives up, and giving it up. Call under the world lock.</summary>
internal sealed class ResetElixirs(WorldTables tables, CodexDiscoveries codex, CharacterChanges changes, BagReplicator replicator)
{
    /// <summary>Gets the elixir a reset takes: the one in hand, or else the first in the bag.</summary>
    public bool TryFind(PlayerState state, out ushort elixirSlot, out uint elixirItemId)
    {
        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        ushort held = state.Session.SelectedHotbarSlot;
        if (held < bagLimit && this.Resets(state.Inventory.GetSlot(held), out elixirItemId))
        {
            elixirSlot = held;
            return true;
        }

        for (ushort i = 0; i < bagLimit; i++)
        {
            if (this.Resets(state.Inventory.GetSlot(i), out elixirItemId))
            {
                elixirSlot = i;
                return true;
            }
        }

        elixirSlot = ushort.MaxValue;
        elixirItemId = 0U;
        return false;
    }

    public void Consume(PlayerState state, ushort elixirSlot, uint elixirItemId)
    {
        _ = state.Inventory.TryConsumeOne(elixirSlot, out _);
        codex.RecordItemDiscoveredLocked(state, elixirItemId);
        changes.MarkDirty(state, inventoryChanged: true);
        replicator.StageSlot(state, elixirSlot);
    }

    private bool Resets(in ItemSlot slot, out uint itemId)
    {
        itemId = slot.ItemId;
        return !slot.IsEmpty &&
               slot.Quantity > 0 &&
               tables.ItemRules.Items.TryGet(slot.ItemId, out ItemArchetype? def) &&
               def.ResetsAttributes;
    }
}
