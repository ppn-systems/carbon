// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Death;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Death;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Lava;

/// <summary>
/// Lava burns (ADR-227 D8): a player who stands in it loses a share of full health every second, by the clock and not by
/// the step, and is set on fire. Call under the world lock.
/// </summary>
internal sealed class LavaBurn(
    WorldTraits traits,
    IWorldClock clock,
    ushort tickRate,
    ChunkWorld2D chunkWorld,
    WorldSimulation simulation,
    DuelService duels,
    BlowInterruption blows,
    StatusEffectService statusEffects,
    CombatAnnouncer announcer,
    PlayerDeath death) : ILavaBurns
{
    /// <summary>The share of full health one second in lava takes.</summary>
    public const float HealthShare = 0.06f;

    /// <inheritdoc/>
    public void StepLocked(PlayerState state)
    {
        if (state.IsBoundAshore)
        {
            state.IsBoundAshore = false;
            return;
        }

        ulong tick = clock.CurrentTick;
        if (!traits.IsDeep ||
            tick < state.NextLavaTick ||
            state.IsUnharmable(tick) ||
            !simulation.Entities.HasTransform(state.Entity) ||
            !simulation.Entities.HasHealth(state.Entity))
        {
            return;
        }

        // A jump over it is not standing in it.
        if (simulation.Entities.TryGetComponent(state.Entity, out JumpComponent jump) && jump.IsAirborne)
        {
            return;
        }

        Vector2 position = simulation.Entities.GetTransform(state.Entity).Position;
        if (!LavaShore.IsInLava(chunkWorld, position))
        {
            return;
        }

        state.NextLavaTick = tick + tickRate;

        // ADR-084 D8: the world is not held off by a duel.
        duels.CancelLocked(state);
        HealthComponent hp = simulation.Entities.GetHealth(state.Entity);
        float damage = hp.Max * HealthShare;
        float left = MathF.Max(0f, hp.Current - damage);
        simulation.Entities.SetHealth(state.Entity, new HealthComponent(left, hp.Max));
        simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        state.LastCombatDamageTick = tick;
        state.IsStatsDirty = true;
        state.IsPersistenceDirty = true;
        blows.InterruptLocked(state);
        this.SetOnFire(state, tick);

        bool killed = left <= 0f;
        announcer.QueueCombatHit(position, 0UL, state.Session.PlayerNetworkId, damage, left, false, killed);
        if (killed)
        {
            death.KillPlayerLocked(state, 0UL, position, DeathCause.Lava);
        }
    }

    // One flame, lit again only when it has gone out: stacked it would take more than the lava itself.
    private void SetOnFire(PlayerState state, ulong tick)
    {
        if (!statusEffects.Catalog.TryGetByKey(StatusEffectKeys.Burning, out StatusEffectDefinition burning))
        {
            return;
        }

        StatusDurationWard ward = StatusDurationWard.Of(state, statusEffects.HasDungeonWard(state.Entity));
        float seconds = burning.DurationSeconds * ward.ScaleFor(StatusEffectKeys.Burning);
        if (seconds <= 0f)
        {
            return;
        }

        if (!statusEffects.HasActiveKey(state.Entity, StatusEffectKeys.Burning))
        {
            _ = statusEffects.Apply(state.Entity, StatusEffectKeys.Burning, StatusSource.None, 0, seconds);
        }

        state.LavaFireUntilTick = tick + (ulong)MathF.Ceiling(burning.DurationSeconds * tickRate);
    }
}
