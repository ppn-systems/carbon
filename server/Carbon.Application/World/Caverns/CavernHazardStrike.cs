// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Death;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities.Death;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Caverns;

/// <summary>What a triggered cavern hazard does to the player who stands on it. Call under the world lock.</summary>
internal sealed class CavernHazardStrike(
    DuelService duels,
    WorldSimulation simulation,
    BlowInterruption blows,
    StatusEffectService statusEffects,
    CombatAnnouncer announcer,
    PlayerDeath death,
    IWorldClock clock)
{
    /// <summary>Takes the health, gives the status and kills the player whom the blow leaves with none.</summary>
    public void StrikeLocked(PlayerState state, in CavernHazardEffect effect, Vector2 pos)
    {
        // ADR-084 D8: the world is not held off by a duel; it is called off, then the hazard hits in full.
        duels.CancelLocked(state);
        HealthComponent hp = simulation.Entities.GetHealth(state.Entity);
        float nextHp = MathF.Max(0f, hp.Current - effect.Damage);
        simulation.Entities.SetHealth(state.Entity, new HealthComponent(nextHp, hp.Max));
        simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        state.LastCombatDamageTick = clock.CurrentTick;
        state.IsStatsDirty = true;
        blows.InterruptLocked(state);

        bool hasDungeonWard = statusEffects.HasDungeonWard(state.Entity);
        StatusDurationWard ward = StatusDurationWard.Of(state, hasDungeonWard);
        float wardedDuration = effect.StatusDurationSeconds * ward.ScaleFor(effect.StatusEffectKey);
        if (wardedDuration > 0f)
        {
            _ = statusEffects.Apply(
                state.Entity,
                effect.StatusEffectKey,
                StatusSource.Monster,
                0,
                wardedDuration,
                effect.StatusLevel);
        }

        bool killed = nextHp <= 0f;
        if (simulation.TryGetNetworkIdentity(state.Entity, out NetworkIdentity netId))
        {
            announcer.QueueCombatHit(pos, 0UL, netId.NetworkId, effect.Damage, nextHp, false, killed);
        }

        if (killed)
        {
            death.KillPlayerLocked(state, 0UL, pos, DeathCause.Monster);
        }
    }
}
