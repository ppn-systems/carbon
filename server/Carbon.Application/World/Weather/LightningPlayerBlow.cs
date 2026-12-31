// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Weather;

/// <summary>What a strike does to a player: it leaves them 1 HP at least (ADR-091 D4). Call under the world lock.</summary>
internal sealed class LightningPlayerBlow(WorldSimulation simulation, IWorldClock clock, BlowToll toll, CombatAnnouncer announcer)
{
    public void StrikeLocked(PlayerState state, Vector2 at, HealthComponent hp, float damage)
    {
        // ADR-084: nothing but the opponent affects a fighter, the sky included.
        if (state.Bout is not null || state.IsUnharmable(clock.CurrentTick) || hp.Current <= 1f || damage <= 0f)
        {
            return;
        }

        float left = MathF.Max(1f, hp.Current - damage);
        simulation.Entities.SetHealth(state.Entity, new HealthComponent(left, hp.Max));
        simulation.MarkDirty(state.Entity, Simulation.Networking.EntityDirtyMask.Health);
        state.LastCombatDamageTick = clock.CurrentTick;
        state.IsStatsDirty = true;
        state.IsPersistenceDirty = true;
        toll.ShakeLocked(state);
        announcer.QueueCombatHit(at, 0UL, state.Session.PlayerNetworkId, hp.Current - left, left, false, false);
    }
}
