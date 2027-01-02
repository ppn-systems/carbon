// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Blasts;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Actions;

/// <summary>Uses what is lit as it leaves the hand: a firework or a charge. Neither waits for the potions.</summary>
internal sealed class LitItemUse(FireworkLaunch fireworks, ChargeSetDown charges)
{
    private readonly FireworkLaunch _fireworks = fireworks ?? throw new ArgumentNullException(nameof(fireworks));
    private readonly ChargeSetDown _charges = charges ?? throw new ArgumentNullException(nameof(charges));

    /// <summary>Returns whether <paramref name="item"/> is one of them, used or refused.</summary>
    public bool TryUse(PlayerState state, ItemArchetype item, in ItemSlot slot)
    {
        if (item.Firework > 0)
        {
            _fireworks.Launch(state, item);
            return true;
        }

        if (item.Charge is { } charge)
        {
            _charges.SetDown(state, item, charge, in slot);
            return true;
        }

        return false;
    }
}
