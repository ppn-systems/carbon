// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Blasts;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Actions;

/// <summary>Uses what leaves the hand and goes off: a firework or a charge. Neither waits for the potions.</summary>
internal sealed class ThrownItemUse(FireworkLaunch fireworks, ChargeThrow charges)
{
    private readonly FireworkLaunch _fireworks = fireworks ?? throw new ArgumentNullException(nameof(fireworks));
    private readonly ChargeThrow _charges = charges ?? throw new ArgumentNullException(nameof(charges));

    /// <summary>Returns whether <paramref name="item"/> is one of them, thrown or refused.</summary>
    public bool TryUse(PlayerState state, ItemArchetype item, in ItemSlot slot)
    {
        if (item.Firework > 0)
        {
            _fireworks.Launch(state, item);
            return true;
        }

        if (item.Charge is { } charge)
        {
            _charges.Throw(state, item, charge, in slot);
            return true;
        }

        return false;
    }
}
