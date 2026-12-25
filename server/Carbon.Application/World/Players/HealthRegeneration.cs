// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Needs;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players;

/// <summary>
/// Out-of-combat HP regeneration (progression.json: flat + % of max HP per second) after 6 s without a hit.
/// Call under the world lock.
/// </summary>
internal sealed class HealthRegeneration(
    WorldSimulation simulation,
    IWorldClock clock,
    ushort tickRate,
    NeedsService needs,
    StatusEffectService statusEffects,
    NeedsStatusEffects needsStatuses)
{
    /// <summary>Heals the player once a second, when nothing holds it back.</summary>
    public void StepLocked(PlayerState observer)
    {
        if ((clock.CurrentTick % tickRate) != 0UL ||
            observer.IsInCombat(clock.CurrentTick, tickRate) ||
            needs.IsHealthRegenBlocked(observer.Entity) ||
            !simulation.Entities.HasHealth(observer.Entity))
        {
            return;
        }

        HealthComponent php = simulation.Entities.GetHealth(observer.Entity);
        if (php.Current > 0f && php.Current < php.Max)
        {
            float healAmount = MathF.Max(0f, observer.Stats.HealthRegenPerSecond) * (statusEffects.TryGetBuffer(observer.Entity, out StatusEffectBuffer regen) ? regen.HealthRegenMultiplier : 1f)
                * needsStatuses.HealthRegenMultiplier(observer.Entity, needs.Config);
            simulation.Entities.SetHealth(observer.Entity, HealthMath.Heal(in php, healAmount));
            simulation.MarkDirty(observer.Entity, EntityDirtyMask.Health);
            observer.IsPersistenceDirty = true;
        }
    }
}
