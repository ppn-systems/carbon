// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Actions;

/// <summary>
/// Uses the item in the hand when it is eaten or used up, asking in one order: food, firework, the wait, taming bait,
/// a map at the wrong place, a map, a scroll, then what a consumable is taken for. Called only under the world lock.
/// </summary>
internal sealed class ConsumableUseService(
    SurvivalService survival,
    FireworkLaunch fireworks,
    ConsumableWait wait,
    ScrollMapAndBaitUse ownRules,
    ConsumablePurpose purpose,
    HeldItemUse held,
    WorldTables tables)
{
    private readonly SurvivalService _survival = survival ?? throw new ArgumentNullException(nameof(survival));
    private readonly FireworkLaunch _fireworks = fireworks ?? throw new ArgumentNullException(nameof(fireworks));
    private readonly ConsumableWait _wait = wait ?? throw new ArgumentNullException(nameof(wait));
    private readonly ScrollMapAndBaitUse _ownRules = ownRules ?? throw new ArgumentNullException(nameof(ownRules));
    private readonly ConsumablePurpose _purpose = purpose ?? throw new ArgumentNullException(nameof(purpose));
    private readonly HeldItemUse _held = held ?? throw new ArgumentNullException(nameof(held));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));

    /// <summary>Returns whether the press went to the item in <paramref name="activeSlot"/>, used or refused.</summary>
    public bool TryUse(PlayerState state, in ItemSlot activeSlot)
    {
        int eatingBefore = state.EatingSlot;
        if (_survival.TryBeginEatingActiveSlotLocked(state, in activeSlot))
        {
            if (eatingBefore < 0 && state.EatingSlot >= 0)
            {
                _held.Show(state, in activeSlot, isMeal: true);
            }

            return true;
        }

        if (activeSlot.IsEmpty || activeSlot.Quantity <= 0 ||
            !_tables.ItemRules.Items.TryGet(activeSlot.ItemId, out ItemArchetype? item) ||
            item.Category != ItemCategory.Consumable)
        {
            return false;
        }

        if (item.Firework > 0)
        {
            _fireworks.Launch(state, item);
            return true;
        }

        // A map out of place does nothing and starts no wait; the client says why before it sends.
        if (!_wait.IsOver(state.Entity) || _ownRules.IsOutOfPlace(item.Id))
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
