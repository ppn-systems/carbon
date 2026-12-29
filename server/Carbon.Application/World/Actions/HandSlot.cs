// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Actions;

/// <summary>The hotbar slot in a player's hand: what it holds, and changing it. Called only under the world lock.</summary>
internal sealed class HandSlot(DerivedStats derived, IWornGear gear, ICharacterChanges characters)
{
    private readonly DerivedStats _derived = derived ?? throw new ArgumentNullException(nameof(derived));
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

        _derived.Recompute(state, state.PendingAttackAbility);
        _gear.BroadcastEquipment(state);
        state.IsStatsDirty = true;
        _characters.MarkDirty(state, inventoryChanged: false);
    }
}
