// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Ports;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Death;
using Carbon.Maps.Underworld;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Lava;

/// <summary>
/// Lava burns (ADR-227 D8): a player who stands in it loses a share of full health every second, by the clock and not by
/// the step, and is set on fire. Call under the world lock.
/// </summary>
internal sealed class LavaBurn(LavaGround ground, WorldSimulation simulation, LavaStrike strike) : ILavaBurns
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

        ulong tick = ground.Clock.CurrentTick;
        if (!ground.Traits.IsDeep ||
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
        if (!LavaShore.IsInLava(ground.ChunkWorld, position))
        {
            return;
        }

        state.NextLavaTick = tick + ground.TickRate;

        // ADR-084 D8: the world is not held off by a duel.
        strike.Duels.CancelLocked(state);
        HealthComponent hp = simulation.Entities.GetHealth(state.Entity);
        float damage = hp.Max * HealthShare;
        float left = MathF.Max(0f, hp.Current - damage);
        simulation.Entities.SetHealth(state.Entity, new HealthComponent(left, hp.Max));
        simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        state.LastCombatDamageTick = tick;
        state.IsStatsDirty = true;
        state.IsPersistenceDirty = true;
        strike.Blows.InterruptLocked(state);
        this.SetOnFire(state, tick);

        bool killed = left <= 0f;
        strike.Announcer.QueueCombatHit(position, 0UL, state.Session.PlayerNetworkId, damage, left, false, killed);
        if (killed)
        {
            strike.Death.KillPlayerLocked(state, 0UL, position, DeathCause.Lava);
        }
    }

    // One flame, lit again only when it has gone out: stacked it would take more than the lava itself.
    private void SetOnFire(PlayerState state, ulong tick)
    {
        if (!strike.StatusEffects.Catalog.TryGetByKey(StatusEffectKeys.Burning, out StatusEffectDefinition burning))
        {
            return;
        }

        StatusDurationWard ward = StatusDurationWard.Of(state, strike.StatusEffects.HasDungeonWard(state.Entity));
        float seconds = burning.DurationSeconds * ward.ScaleFor(StatusEffectKeys.Burning);
        if (seconds <= 0f)
        {
            return;
        }

        if (!strike.StatusEffects.HasActiveKey(state.Entity, StatusEffectKeys.Burning))
        {
            _ = strike.StatusEffects.Apply(state.Entity, StatusEffectKeys.Burning, StatusSource.None, 0, seconds);
        }

        state.LavaFireUntilTick = tick + (ulong)MathF.Ceiling(burning.DurationSeconds * ground.TickRate);
    }
}
