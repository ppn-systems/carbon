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
/// What a blast does to the one who threw the charge: a share of full health, which can kill (ADR-228 D7). No other player
/// is ever looked at. Call under the world lock.
/// </summary>
internal sealed class BlastThrower(
    WorldSimulation simulation,
    DuelService duels,
    BlowToll toll,
    CombatAnnouncer announcer,
    PlayerDeath death,
    IWorldClock clock)
{
    public void Harm(PlayerState thrower, Vector2 at, float radius, ItemChargeConfig charge)
    {
        if (charge.SelfHarmShare <= 0f || thrower.IsUnharmable(clock.CurrentTick) ||
            !simulation.Entities.IsAlive(thrower.Entity) || !simulation.Entities.HasTransform(thrower.Entity))
        {
            return;
        }

        Vector2 position = simulation.Entities.GetTransform(thrower.Entity).Position;
        if (Vector2.DistanceSquared(position, at) > radius * radius)
        {
            return;
        }

        // ADR-084 D8: a duel does not hold off the world; it is called off, then the blast hits in full.
        duels.CancelLocked(thrower);
        HealthComponent hp = simulation.Entities.GetHealth(thrower.Entity);
        float damage = hp.Max * charge.SelfHarmShare;
        float left = MathF.Max(0f, hp.Current - damage);
        simulation.Entities.SetHealth(thrower.Entity, new HealthComponent(left, hp.Max));
        simulation.MarkDirty(thrower.Entity, EntityDirtyMask.Health);
        thrower.LastCombatDamageTick = clock.CurrentTick;
        thrower.IsStatsDirty = true;
        thrower.IsPersistenceDirty = true;
        toll.ShakeLocked(thrower);

        bool killed = left <= 0f;
        announcer.QueueCombatHit(position, 0UL, thrower.Session.PlayerNetworkId, hp.Current - left, left, false, killed);
        if (killed)
        {
            death.KillPlayerLocked(thrower, 0UL, position, DeathCause.Explosion);
        }
    }
}
