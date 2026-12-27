// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Survival.Events;

namespace Carbon.Application.World.Death;

/// <summary>What a death ends that the rift does not: protection, meal and sleep. Call under the world lock.</summary>
internal sealed class DeathEndings(PlayerProtection protection, PlayerMeals meals, PlayerRest rest)
{
    public void EndProtectionLocked(PlayerState victim) => protection.EndLocked(victim);

    /// <summary>Waking can grant an effect, so this comes before the effects are cleared.</summary>
    public void EndMealAndSleepLocked(PlayerState victim)
    {
        meals.StopLocked(victim, MealInterruptReason.Died);
        rest.WakeLocked(victim);
    }
}
