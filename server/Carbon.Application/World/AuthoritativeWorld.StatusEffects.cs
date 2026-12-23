// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;
using Carbon.Simulation.ECS.Components;

namespace Carbon.Application.World;

/// <summary>
/// Status effect integration (ADR-029): damage pulses become tinted combat hits and route lethal ones through the death
/// path, and the owner's effect list is staged for replication when it changes.
/// </summary>
public sealed partial class AuthoritativeWorld
{
    private void ProcessStatusPulsesLocked()
    {
        ReadOnlySpan<StatusPulseEvent> pulses = _simulation.ReadEvents<StatusPulseEvent>();
        for (int i = 0; i < pulses.Length; i++)
        {
            StatusPulseEvent pulse = pulses[i];
            if (!pulse.IsDamage || pulse.Applied <= 0f ||
                !_simulation.Entities.HasTransform(pulse.Target) ||
                !_simulation.Entities.HasHealth(pulse.Target))
            {
                continue;
            }

            if (_players.TryGetByEntity(_simulation, pulse.Target, out PlayerState? state))
            {
                if ((state.IsGodMode || state.IsCreative) && !state.IsDead)
                {
                    HealthComponent currentHp = _simulation.Entities.GetHealth(state.Entity);
                    _simulation.Entities.SetHealth(state.Entity, new HealthComponent(currentHp.Max, currentHp.Max));
                    continue;
                }

                if (state.Bout is { } fighter)
                {
                    this.SettleBoutPulseLocked(state, fighter, in pulse);
                    state.IsStatsDirty = true;
                    continue;
                }

                ulong victimNetId = state.Session.PlayerNetworkId;
                ulong attackerNetId = _simulation.TryGetNetworkIdentity(pulse.Caster, out NetworkIdentity caster) ? caster.NetworkId : victimNetId;
                HealthComponent hp = _simulation.Entities.GetHealth(state.Entity);
                state.IsStatsDirty = true;

                // Flag only: the next flush builds the record (audit round 3, ALLOC-2). Snapshotting here built a whole
                // CharacterRecord, progression blob and status string included, on every pulse of every afflicted player.
                state.IsPersistenceDirty = true;
                this.QueueCombatHitLocked(
                    _simulation.Entities.GetTransform(state.Entity).Position,
                    attackerNetId,
                    victimNetId,
                    pulse.Applied,
                    hp.Current,
                    false,
                    false,
                    (ushort)pulse.EffectId,
                    pulse.Level);

                if (hp.Current <= 0f && !state.IsDead)
                {
                    // A lethal pulse (bleeding) enters the same dead state as a hit (ADR-031), which also clears every effect.
                    Vector2 deathPos = _simulation.Entities.GetTransform(state.Entity).Position;
                    DeathCause cause = _oxygen.IsDrowningEffect((ushort)pulse.EffectId) ? DeathCause.Drowning : DeathCause.Monster;
                    this.KillPlayerLocked(state, attackerNetId, deathPos, cause);
                    this.QueueCombatHitLocked(deathPos, attackerNetId, victimNetId, 0f, 0f, false, true);
                }
            }
            else if (_simulation.TryGetNetworkIdentity(pulse.Target, out NetworkIdentity monsterNet))
            {
                HealthComponent hp = _simulation.Entities.GetHealth(pulse.Target);
                Vector2 mPos = _simulation.Entities.GetTransform(pulse.Target).Position;
                ulong attackerNetId = _simulation.TryGetNetworkIdentity(pulse.Caster, out NetworkIdentity caster) ? caster.NetworkId : 0UL;
                bool killed = hp.Current <= 0f;
                if (_players.TryGetByEntity(_simulation, pulse.Caster, out PlayerState? dotCaster) &&
                    !this.TryRecordWorldBossPulseLocked(dotCaster, monsterNet.NetworkId, pulse.Applied))
                {
                    this.OnMonsterDamagedLocked(dotCaster, monsterNet.NetworkId, pulse.Applied, killed);
                }

                this.QueueCombatHitLocked(
                    mPos,
                    attackerNetId,
                    monsterNet.NetworkId,
                    pulse.Applied,
                    MathF.Max(0f, hp.Current),
                    false,
                    killed,
                    (ushort)pulse.EffectId,
                    pulse.Level);

                if (killed)
                {
                    if (dotCaster is not null)
                    {
                        this.OnMonsterKilledLocked(dotCaster, monsterNet.NetworkId, mPos);
                    }
                    else
                    {
                        _ = _actorsByNetworkId.Remove(monsterNet.NetworkId);
                    }

                    _simulation.DespawnEntity(pulse.Target);
                }
            }
        }

        _simulation.ClearEvents<StatusPulseEvent>();
    }

    /// <summary>
    /// Stages the owner's status effect list when the buffer version or the derived needs conditions changed since the last
    /// send (ADR-029 D9). Only the owning connection receives it.
    /// </summary>
    private void QueueStatusEffectSyncLocked(PlayerState state)
    {
        if (!_statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer buffer))
        {
            return;
        }

        uint version = buffer.Version;
        int derived = _statusEffects.ComputeDerivedSignature(state.Entity, _needs.Config);
        if (version == state.StatusSyncedVersion && derived == state.StatusSyncedDerived)
        {
            return;
        }

        // A change can add or remove a persisted effect (poison, bleeding, rested), so save the character with it.
        if (version != state.StatusSyncedVersion && state.StatusSyncedVersion != uint.MaxValue)
        {
            this.MarkCharacterDirtyLocked(state, inventoryChanged: false);
        }

        state.StatusSyncedVersion = version;
        state.StatusSyncedDerived = derived;
        OutboundBatch pending = _outbound.Pending;
        int offset = pending.StatusEntries.Count;
        _statusEffects.CollectEntries(state.Entity, _needs.Config, pending.StatusEntries);
        pending.StatusSyncs.Add(new OutboundStatusSync(state.Session.ConnectionId, offset, pending.StatusEntries.Count - offset));
    }
}
