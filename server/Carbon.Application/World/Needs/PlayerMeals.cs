// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using Carbon.Simulation.World;
using Carbon.Survival.Events;
using Carbon.Survival.Systems;

namespace Carbon.Application.World.Needs;

/// <summary>The timed meal of a player, from its start to what stops it. Call under the world lock.</summary>
internal sealed class PlayerMeals(WorldSimulation simulation, NeedsService needs) : IMealStop
{
    /// <summary>
    /// Starts a meal when the active slot holds a food from <c>food.json</c>. The item code is resolved from the
    /// built-in catalog first, then from the data-driven economy catalog (<c>items.json</c>).
    /// </summary>
    /// <returns>Whether the slot holds a food, which is then handled here and never used as a potion.</returns>
    public bool TryBeginActiveSlotLocked(PlayerState state, in ItemSlot activeSlot)
    {
        if (activeSlot.IsEmpty || activeSlot.Quantity <= 0)
        {
            return false;
        }

        if (!needs.TryGetFoodCode(activeSlot.ItemId, out string code))
        {
            return false;
        }

        OpStatus status = needs.BeginEat(state.Entity, code);
        if (status == OpStatus.Ok)
        {
            state.EatingSlot = state.Session.SelectedHotbarSlot;
            state.EatingItemId = activeSlot.ItemId;
            state.IsStatsDirty = true;
        }

        // Conflict (already eating or too full) is handled here too.
        return true;
    }

    /// <summary>Stops the meal; the slot it reserved is forgotten when the interruption is read.</summary>
    public void InterruptLocked(PlayerState state, MealInterruptReason reason) =>
        _ = EatActionSystem.CancelEat(simulation, state.Entity, reason);

    /// <summary>Stops the meal and forgets the reserved slot at once.</summary>
    public void StopLocked(PlayerState state, MealInterruptReason reason)
    {
        this.InterruptLocked(state, reason);
        state.EatingSlot = -1;
    }

    /// <summary>
    /// Stops the meal when the food left its reserved slot (dropped, moved, traded), so nothing is eaten for free.
    /// </summary>
    public void StopIfFoodMovedLocked(PlayerState state)
    {
        if (state.EatingSlot >= 0 && EatActionSystem.IsEating(simulation, state.Entity))
        {
            ItemSlot reserved = state.Inventory.GetSlot(state.EatingSlot);
            if (reserved.IsEmpty || reserved.ItemId != state.EatingItemId)
            {
                _ = EatActionSystem.CancelEat(simulation, state.Entity);
            }
        }
    }
}
