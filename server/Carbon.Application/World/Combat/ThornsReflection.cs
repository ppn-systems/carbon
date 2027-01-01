// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Players;
using Carbon.Combat;
using Carbon.Items.Enchanting;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat;

/// <summary>
/// Reflects the victim's barbed-veil share (ADR-052, at most a few percent) of a physical hit back to the attacking
/// monster through the ordinary player-hit path (armor and aggro apply; weapon enchants do not). Reflection never
/// finishes a monster: the hit leaves it one hit point. Call under the world lock.
/// </summary>
internal sealed class ThornsReflection(WorldSimulation simulation, Dictionary<ulong, NpcActorProfile> actorsByNetworkId, MonsterDamage monsters)
{
    private readonly Entity[] _struck = new Entity[1];

    /// <summary>Reflects the share of <paramref name="taken"/> when the attacker is a monster that is still there.</summary>
    public void ReflectLocked(PlayerState victim, ulong attackerNetId, Vector2 defPos, float taken)
    {
        float share = victim.Enchants.Fraction(EnchantEffect.ThornsPercent);
        if (share <= 0f ||
            !actorsByNetworkId.ContainsKey(attackerNetId) ||
            !simulation.TryGetEntityByNetworkId(attackerNetId, out Entity attacker) ||
            !simulation.Entities.IsAlive(attacker))
        {
            return;
        }

        float whole = ThornsRule.TakeWholePoints(victim.ThornsCarry, taken * share, out float carried);
        victim.ThornsCarry = carried;
        if (whole < 1f)
        {
            return;
        }

        Vector2 attackerPos = simulation.Entities.HasTransform(attacker) ? simulation.Entities.GetTransform(attacker).Position : defPos;
        Vector2 away = attackerPos - defPos;
        Vector2 dir = away.LengthSquared() > 1e-4f ? Vector2.Normalize(away) : Vector2.UnitX;
        _struck[0] = attacker;
        _ = monsters.ApplyMonsterHits(
            victim,
            _struck,
            new PlayerBlow(From: defPos, Aim: dir, Damage: whole, IsCritical: false, KnockbackSpeed: 0f, LeavesOneHealth: true));
    }
}
