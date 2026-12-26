// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.WorldBoss;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Weather;

/// <summary>
/// What a strike does to a monster (ADR-091 D4). A treasure guard is left with 1 HP at least, since its hunt would take
/// its death for a fight that was left; another monster that dies pays nothing. The event boss is
/// passed over. Call under the world lock.
/// </summary>
internal sealed class LightningMonsterBlow(
    WorldSimulation simulation,
    CombatService combat,
    TreasureGuards treasureGuards,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    WorldBossFight boss)
{
    public void StrikeLocked(Entity target, Vector2 at, HealthComponent hp, float damage)
    {
        if (boss.IsEventBoss(target) || hp.Current <= 0f || !simulation.TryGetNetworkIdentity(target, out NetworkIdentity monster))
        {
            return;
        }

        float floor = treasureGuards.IsGuardLocked(target) ? MathF.Min(1f, hp.Current) : 0f;
        float left = MathF.Max(floor, hp.Current - damage);
        simulation.Entities.SetHealth(target, new HealthComponent(left, hp.Max));
        simulation.MarkDirty(target, Carbon.Simulation.Networking.EntityDirtyMask.Health);
        combat.QueueCombatHit(at, 0UL, monster.NetworkId, hp.Current - left, left, false, left <= 0f);
        if (left <= 0f)
        {
            _ = actorsByNetworkId.Remove(monster.NetworkId);
            simulation.DespawnEntity(target);
        }
    }
}
