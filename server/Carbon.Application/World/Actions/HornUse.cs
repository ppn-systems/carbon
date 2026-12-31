// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Defence;
using Carbon.Application.World.Players;
using Carbon.Application.World.WorldBoss.Spawning;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Actions;

/// <summary>The two horns one blows from the bag: one calls a siege on a base (ADR-096), one calls a world boss (ADR-201).</summary>
internal sealed class HornUse(WarHorn war, BossHorn boss)
{
    /// <summary>
    /// Blows the horn <paramref name="item"/> is, if it is one; <paramref name="outcome"/> then says whether it is used up.
    /// </summary>
    public bool TryBlow(PlayerState state, ItemArchetype item, out ConsumableOutcome outcome)
    {
        outcome = ConsumableOutcome.Refused;
        if (item.StartsDefence)
        {
            outcome = war.TryBlowLocked(state) ? ConsumableOutcome.Done : ConsumableOutcome.Refused;
            return true;
        }

        if (!item.CallsWorldBoss)
        {
            return false;
        }

        // The horn for a boss is spent later, when the boss is announced.
        boss.BlowLocked(state);
        return true;
    }
}
