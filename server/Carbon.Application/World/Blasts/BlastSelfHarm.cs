// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Core;
using Carbon.Application.World.Death;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Entities.Death;
using Carbon.Items.Definitions;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Blasts;

/// <summary>
/// What a blast does to the one who set the charge: a share of full health, which can kill (ADR-228 D7). No other player
/// is ever looked at. Call under the world lock.
/// </summary>
internal sealed class BlastSelfHarm(
    WorldSimulation simulation,
    DuelService duels,
    BlowToll toll,
    CombatAnnouncer announcer,
    PlayerDeath death,
    IWorldClock clock)
{
    public void Harm(PlayerState owner, Vector2 at, float radius, ItemChargeConfig charge)
    {
        if (charge.SelfHarmShare <= 0f || owner.IsUnharmable(clock.CurrentTick) ||
            !simulation.Entities.IsAlive(owner.Entity) || !simulation.Entities.HasTransform(owner.Entity))
        {
            return;
        }

        Vector2 position = simulation.Entities.GetTransform(owner.Entity).Position;
        if (Vector2.DistanceSquared(position, at) > radius * radius)
        {
            return;
        }

        // ADR-084 D8: a duel does not hold off the world; it is called off, then the blast hits in full.
        duels.CancelLocked(owner);
        HealthComponent hp = simulation.Entities.GetHealth(owner.Entity);
        float damage = hp.Max * charge.SelfHarmShare;
        float left = MathF.Max(0f, hp.Current - damage);
        simulation.Entities.SetHealth(owner.Entity, new HealthComponent(left, hp.Max));
        simulation.MarkDirty(owner.Entity, EntityDirtyMask.Health);
        owner.LastCombatDamageTick = clock.CurrentTick;
        owner.IsStatsDirty = true;
        owner.IsPersistenceDirty = true;
        toll.ShakeLocked(owner);

        bool killed = left <= 0f;
        announcer.QueueCombatHit(position, 0UL, owner.Session.PlayerNetworkId, hp.Current - left, left, false, killed);
        if (killed)
        {
            death.KillPlayerLocked(owner, 0UL, position, DeathCause.Explosion);
        }
    }
}
