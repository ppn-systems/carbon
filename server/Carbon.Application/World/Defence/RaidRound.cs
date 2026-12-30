// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Grounds;

namespace Carbon.Application.World.Defence;

/// <summary>The raids' share of a world tick: the horns owed once a second, then every running battle.</summary>
internal sealed class RaidRound(
    DefenceGrounds grounds, GuardPosts posts, OwedHorns horns, RaidStep step, IWorldClock clock, ushort tickRate)
{
    /// <summary>One tick. Call under the world lock.</summary>
    public void TickLocked()
    {
        if (clock.CurrentTick % tickRate == 0UL)
        {
            horns.ReturnLocked();
        }

        // Backwards: a battle that ends leaves the list.
        for (int i = grounds.Battles.Count - 1; i >= 0; i--)
        {
            DefenceBattle battle = grounds.Battles[i];
            step.Take(battle, battle.Clock.Tick(posts.Stands(battle.PostX, battle.PostY), tickRate));
        }
    }
}
