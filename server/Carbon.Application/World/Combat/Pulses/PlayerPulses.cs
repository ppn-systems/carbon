// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Bouts;
using Carbon.Application.World.Core;
using Carbon.Application.World.Death;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Water;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities.Death;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Pulses;

/// <summary>
/// A damage pulse on a player: a tinted combat hit, and a lethal one goes the way of death. Call under the world lock.
/// </summary>
internal sealed class PlayerPulses(
    WorldSimulation simulation,
    BoutPulse bouts,
    CombatAnnouncer announcer,
    PlayerDeath death,
    OxygenService oxygen,
    IWorldClock clock)
{
    public void PulseLocked(PlayerState state, in StatusPulseEvent pulse)
    {
        if ((state.IsGodMode || state.IsCreative) && !state.IsDead)
        {
            HealthComponent currentHp = simulation.Entities.GetHealth(state.Entity);
            simulation.Entities.SetHealth(state.Entity, new HealthComponent(currentHp.Max, currentHp.Max));
            return;
        }

        if (state.Bout is { } fighter)
        {
            bouts.SettleLocked(state, fighter, in pulse);
            state.IsStatsDirty = true;
            return;
        }

        ulong victimNetId = state.Session.PlayerNetworkId;
        ulong attackerNetId = simulation.TryGetNetworkIdentity(pulse.Caster, out NetworkIdentity caster) ? caster.NetworkId : victimNetId;
        HealthComponent hp = simulation.Entities.GetHealth(state.Entity);
        state.IsStatsDirty = true;

        // Flag only: the next flush builds the record (audit round 3, ALLOC-2). Snapshotting here built a whole
        // CharacterRecord, progression blob and status string included, on every pulse of every afflicted player.
        state.IsPersistenceDirty = true;
        announcer.QueueCombatHit(
            simulation.Entities.GetTransform(state.Entity).Position,
            new CombatHitSnapshot(
                AttackerNetworkId: attackerNetId,
                DefenderNetworkId: victimNetId,
                Damage: pulse.Applied,
                RemainingHealth: hp.Current,
                IsCritical: false,
                IsKilled: false,
                StatusEffectId: (ushort)pulse.EffectId,
                StatusEffectLevel: pulse.Level));

        if (hp.Current <= 0f && !state.IsDead)
        {
            // A lethal pulse (bleeding) enters the same dead state as a hit (ADR-031), which also clears every effect.
            Vector2 deathPos = simulation.Entities.GetTransform(state.Entity).Position;
            DeathCause cause = this.CauseOf(state, (ushort)pulse.EffectId, fromNobody: attackerNetId == victimNetId);
            death.KillPlayerLocked(state, attackerNetId, deathPos, cause);
            announcer.QueueCombatHit(deathPos, attackerNetId, victimNetId, 0f, 0f, false, true);
        }
    }

    // A pulse of nobody's while the fire of the lava still burns is the lava's.
    private DeathCause CauseOf(PlayerState state, ushort effectId, bool fromNobody)
    {
        if (oxygen.IsDrowningEffect(effectId))
        {
            return DeathCause.Drowning;
        }

        return fromNobody && clock.CurrentTick <= state.LavaFireUntilTick ? DeathCause.Lava : DeathCause.Monster;
    }
}
