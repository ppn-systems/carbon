// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Survival.Events;

namespace Carbon.Application.World.Death;

/// <summary>The meal and the sleep a death ends, which the rift does not. Call under the world lock.</summary>
internal sealed class DeathEndings(PlayerMeals meals, PlayerRest rest)
{
    /// <summary>Waking can grant an effect, so this comes before the effects are cleared.</summary>
    public void EndMealAndSleepLocked(PlayerState victim)
    {
        meals.StopLocked(victim, MealInterruptReason.Died);
        rest.WakeLocked(victim);
    }
}
