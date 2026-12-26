// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Actions;

/// <summary>The hotbar slot in a player's hand: what it holds, and changing it. Called only under the world lock.</summary>
internal sealed class HandSlot(InventoryService inventory, IWornGear gear, ICharacterChanges characters)
{
    private readonly InventoryService _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
    private readonly IWornGear _gear = gear ?? throw new ArgumentNullException(nameof(gear));
    private readonly ICharacterChanges _characters = characters ?? throw new ArgumentNullException(nameof(characters));

    /// <summary>Gets what the hand holds; empty when the selected slot is outside the bag.</summary>
    public static ItemSlot Read(PlayerState state) => state.Session.SelectedHotbarSlot < state.Inventory.Capacity
        ? state.Inventory.GetSlot(state.Session.SelectedHotbarSlot)
        : ItemSlot.Empty;

    /// <summary>Takes the hotbar slot the input asked for into the hand.</summary>
    public void Select(PlayerState state)
    {
        if (state.PendingAttackAbility >= 9 || state.PendingAttackAbility == state.Session.SelectedHotbarSlot)
        {
            return;
        }

        byte tier = _inventory.ResolveHarvestTier(state.Inventory, state.PendingAttackAbility);
        state.Session = state.Session with { SelectedHotbarSlot = state.PendingAttackAbility, SelectedHarvestTier = tier };
        _gear.RecomputeDerivedStats(state);
        _gear.BroadcastEquipment(state);
        state.IsStatsDirty = true;
        _characters.MarkDirty(state, inventoryChanged: false);
    }
}
