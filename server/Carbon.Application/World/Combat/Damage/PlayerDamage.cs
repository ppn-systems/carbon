// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Death;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Entities.Death;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Damage;

/// <summary>The one order of a blow on a player (ADR-031). Call under the world lock.</summary>
internal sealed class PlayerDamage(
    WorldSimulation simulation,
    PlayerHarm harm,
    IncomingDamage incoming,
    CombatAnnouncer announcer,
    BlowToll toll,
    PlayerDeath death,
    SurvivedBlow survived)
{
    /// <summary>Hurts a player: <paramref name="targetEntity"/> is the entity that stands for them.</summary>
    /// <returns>The damage dealt after mitigation; 0 when the hit was avoided or the target cannot be damaged.</returns>
    public float Apply(
        PlayerState victim,
        ulong attackerNetId,
        Entity targetEntity,
        ulong targetNetId,
        Vector2 defPos,
        float rawDamage,
        MonsterBlow? blow)
    {
        if (!harm.MayHurtLocked(victim, targetEntity))
        {
            return 0f;
        }

        DamageKind kind = blow?.Kind ?? DamageKind.Physical;
        int attackerLevel = blow?.Level ?? incoming.LevelOfPower(victim.Power);
        float dealt = incoming.Resolve(victim, rawDamage, kind, attackerLevel, out bool avoided);
        if (avoided)
        {
            // A dodged (or refused) hit deals nothing and does not count as a hit; clients show it as a miss.
            announcer.QueueCombatHit(defPos, attackerNetId, targetNetId, 0f, simulation.Entities.GetHealth(targetEntity).Current, false, false);
            return 0f;
        }

        toll.ChargeLocked(victim);

        HealthComponent hp = simulation.Entities.GetHealth(targetEntity);
        float nextHp = MathF.Max(0f, hp.Current - dealt);
        bool killed = nextHp <= 0f;
        if (killed)
        {
            // ADR-031: the player stays dead where they fell until they ask to respawn.
            death.KillPlayerLocked(victim, attackerNetId, defPos, DeathCause.Monster, blow?.ArchetypeId ?? 0);
        }
        else
        {
            simulation.Entities.SetHealth(targetEntity, new HealthComponent(nextHp, hp.Max));
            Wound wound = new(
                Target: targetEntity,
                TargetNetworkId: targetNetId,
                AttackerNetworkId: attackerNetId,
                Position: defPos,
                Kind: kind,
                Dealt: dealt,
                MaxHealth: hp.Max);
            survived.LeaveLocked(victim, in wound, blow);
        }

        simulation.MarkDirty(targetEntity, EntityDirtyMask.Health);
        announcer.QueueCombatHit(defPos, attackerNetId, targetNetId, dealt, nextHp, false, killed);
        return dealt;
    }
}
