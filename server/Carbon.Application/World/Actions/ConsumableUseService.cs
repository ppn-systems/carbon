// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Treasure.Maps;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Actions;

/// <summary>
/// Uses the item in the hand when it is eaten or used up, asking in one order: food, firework or charge, a bag, the wait, taming bait,
/// a map at the wrong place, a map, a scroll, then what a consumable is taken for. Called only under the world lock.
/// </summary>
internal sealed class ConsumableUseService(
    PlayerMeals meals,
    ThrownItemUse thrown,
    BagUse bags,
    ConsumableWait wait,
    ScrollMapAndBaitUse ownRules,
    ConsumablePurpose purpose,
    HeldItemUse held,
    MapUse maps)
{
    private readonly PlayerMeals _meals = meals ?? throw new ArgumentNullException(nameof(meals));
    private readonly ThrownItemUse _thrown = thrown ?? throw new ArgumentNullException(nameof(thrown));
    private readonly BagUse _bags = bags ?? throw new ArgumentNullException(nameof(bags));
    private readonly ConsumableWait _wait = wait ?? throw new ArgumentNullException(nameof(wait));
    private readonly ScrollMapAndBaitUse _ownRules = ownRules ?? throw new ArgumentNullException(nameof(ownRules));
    private readonly ConsumablePurpose _purpose = purpose ?? throw new ArgumentNullException(nameof(purpose));
    private readonly HeldItemUse _held = held ?? throw new ArgumentNullException(nameof(held));
    private readonly MapUse _maps = maps ?? throw new ArgumentNullException(nameof(maps));

    /// <summary>Returns whether the press went to the item in <paramref name="activeSlot"/>, used or refused.</summary>
    public bool TryUse(PlayerState state, in ItemSlot activeSlot)
    {
        int eatingBefore = state.EatingSlot;
        if (_meals.TryBeginActiveSlotLocked(state, in activeSlot))
        {
            if (eatingBefore < 0 && state.EatingSlot >= 0)
            {
                _held.Show(state, in activeSlot, isMeal: true);
            }

            return true;
        }

        if (!_held.TryGetConsumable(in activeSlot, out ItemArchetype? item))
        {
            return false;
        }

        // A bag starts no wait.
        if (_thrown.TryUse(state, item, in activeSlot) || _bags.TryUse(state, item, in activeSlot))
        {
            return true;
        }

        // A map out of place does nothing and starts no wait; the client says why before it sends.
        if (!_wait.IsOver(state.Entity) || _maps.IsOutOfPlace(item.Id))
        {
            return true;
        }

        // The client starts the wait when it sends, so it starts here whether the item is then used or refused.
        _wait.Start(state.Entity, item);

        if (_ownRules.TryUse(state, item))
        {
            return true;
        }

        ConsumableOutcome outcome = _purpose.Take(state, item);
        if (outcome != ConsumableOutcome.Done)
        {
            return outcome == ConsumableOutcome.Refused;
        }

        state.IsStatsDirty = true;
        _held.Show(state, in activeSlot, isMeal: false);

        // A creative character keeps the elixir.
        bool spent = !state.IsCreative || !item.ResetsAttributes;
        if (spent)
        {
            _ = _held.TryTakeOne(state);
        }

        _held.Used(state, item.Id, inventoryChanged: spent);
        return true;
    }
}
