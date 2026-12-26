// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Weather;

/// <summary>What a strike does to a player: it leaves them 1 HP at least (ADR-091 D4). Call under the world lock.</summary>
internal sealed class LightningPlayerBlow(WorldSimulation simulation, IWorldClock clock, MonsterBlowReactions blows, CombatService combat)
{
    public void StrikeLocked(PlayerState state, Vector2 at, HealthComponent hp, float damage)
    {
        // ADR-084: nothing but the opponent affects a fighter, the sky included.
        if (state.Bout is not null || state.IsDead || state.IsGodMode || state.IsCreative || state.IsProtected(clock.CurrentTick) || hp.Current <= 1f || damage <= 0f)
        {
            return;
        }

        float left = MathF.Max(1f, hp.Current - damage);
        simulation.Entities.SetHealth(state.Entity, new HealthComponent(left, hp.Max));
        simulation.MarkDirty(state.Entity, Carbon.Simulation.Networking.EntityDirtyMask.Health);
        state.LastCombatDamageTick = clock.CurrentTick;
        state.IsStatsDirty = true;
        state.IsPersistenceDirty = true;
        blows.OnHit(state);
        combat.QueueCombatHit(at, 0UL, state.Session.PlayerNetworkId, hp.Current - left, left, false, false);
    }
}
