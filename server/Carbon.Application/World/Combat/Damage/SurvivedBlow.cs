// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.StatusEffects;
using Carbon.Creatures;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Damage;

/// <summary>What a blow leaves on a player who lives through it, in its order. Call under the world lock.</summary>
internal sealed class SurvivedBlow(
    WorldSimulation simulation,
    LifeSteal lifeSteal,
    MonsterHitStatuses statuses,
    ThornsReflection thorns,
    CreatureSystems creatures,
    IWorldClock clock)
{
    public void LeaveLocked(
        PlayerState victim,
        Entity target,
        ulong targetNetId,
        ulong attackerNetId,
        Vector2 defPos,
        DamageKind kind,
        float dealt,
        float maxHealth,
        in MonsterBlow? blow)
    {
        if (blow is { } landed)
        {
            // A shot can outlive whoever fired it: the effects still land, with nobody to name as their caster.
            _ = simulation.TryGetEntityByNetworkId(attackerNetId, out Entity attacker);
            lifeSteal.HealLocked(attacker, landed.AffixMask, dealt);
            _ = statuses.OnMonsterHit(new LandedMonsterHit(
                target,
                targetNetId,
                attacker,
                attackerNetId,
                dealt,
                maxHealth,
                clock.CurrentTick,
                creatures.Spawner.IsNight,
                StatusDurationWard.Of(victim),
                landed));
        }

        if (kind == DamageKind.Physical && dealt > 0f)
        {
            thorns.ReflectLocked(victim, attackerNetId, defPos, dealt);
        }
    }
}
