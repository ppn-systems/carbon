// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Fishing;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Survival.Events;

namespace Carbon.Application.World.Needs;

/// <summary>What a blow breaks off: the meal, the fishing line, the sleep and the soak. Call under the world lock.</summary>
internal sealed class BlowInterruption(PlayerMeals meals, FishingLines casts, PlayerRest rest, IBlowBreaks soaking)
{
    public void InterruptLocked(PlayerState victim)
    {
        meals.InterruptLocked(victim, MealInterruptReason.Damaged);
        casts.EndLocked(victim, FishingPhase.Cancelled);
        rest.WakeLocked(victim);
        soaking.BreakLocked(victim);
    }
}
