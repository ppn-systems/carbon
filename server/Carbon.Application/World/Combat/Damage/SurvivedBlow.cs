// Copyright (c) 2026 PPN Systems. All rights reserved.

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
    public void LeaveLocked(PlayerState victim, in Wound wound, in MonsterBlow? blow)
    {
        if (blow is { } landed)
        {
            // A shot can outlive whoever fired it: the effects still land, with nobody to name as their caster.
            _ = simulation.TryGetEntityByNetworkId(wound.AttackerNetworkId, out Entity attacker);
            lifeSteal.HealLocked(attacker, landed.AffixMask, wound.Dealt);
            _ = statuses.OnMonsterHit(new LandedMonsterHit(
                wound.Target,
                wound.TargetNetworkId,
                attacker,
                wound.AttackerNetworkId,
                wound.Dealt,
                wound.MaxHealth,
                clock.CurrentTick,
                creatures.Spawner.IsNight,
                StatusDurationWard.Of(victim),
                landed));
        }

        if (wound.Kind == DamageKind.Physical && wound.Dealt > 0f)
        {
            thorns.ReflectLocked(victim, wound.AttackerNetworkId, wound.Position, wound.Dealt);
        }
    }
}
