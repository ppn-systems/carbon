// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Codex;
using Carbon.Application.World.Core;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Actions;

/// <summary>What a finished meal gives, and the food it takes from the bag. Call under the world lock.</summary>
internal sealed class EatenMeal(
    WorldTables tables,
    CodexDiscoveries codex,
    ConsumableEffects consumables,
    KitchenBonus kitchen,
    BagReplicator replicator,
    ICharacterChanges characters)
{
    public void ConsumeLocked(PlayerState state)
    {
        int slotIndex = state.EatingSlot;
        state.EatingSlot = -1;
        state.IsStatsDirty = true;
        if (slotIndex < 0)
        {
            return;
        }

        ItemSlot slot = state.Inventory.GetSlot(slotIndex);
        if (slot.IsEmpty || slot.ItemId != state.EatingItemId)
        {
            return;
        }

        if (tables.ItemRules.Items.TryGet(slot.ItemId, out ItemArchetype? def))
        {
            codex.RecordItemDiscoveredLocked(state, slot.ItemId);
            _ = consumables.Apply(state, def, kitchen.ScaleFor(state.Entity));
        }

        _ = state.Inventory.TryConsumeOne(slotIndex, out _);
        replicator.StageSlot(state, (ushort)slotIndex);
        characters.MarkDirty(state, inventoryChanged: true);
    }
}
