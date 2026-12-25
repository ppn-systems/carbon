// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Death;
using Carbon.Application.World.Bouts;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Water;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Combat;

namespace Carbon.Application.World.StatusEffects;

/// <summary>
/// Status effect integration (ADR-029): damage pulses become tinted combat hits and route lethal ones through the death
/// path, and the owner's effect list is staged for replication when it changes.
/// </summary>
internal sealed class StatusPulseService
{
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly StatusEffectService _statusEffects;
    private readonly NeedsStatusEffects _needsStatuses;
    private readonly OwnerStatusList _statusList;
    private readonly OxygenService _oxygen;
    private readonly NeedsService _needs;
    private readonly OutboundTickBuffer _outbound;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly ICharacterChanges _characters;
    private readonly PlayerDeathService _death;
    private readonly CombatService _hits;
    private readonly BoutService _bouts;
    private readonly IMonsterPulses _monsters;

    public StatusPulseService(
        PlayerRegistry players,
        WorldSimulation simulation,
        StatusEffectService statusEffects,
        NeedsStatusEffects needsStatuses,
        OwnerStatusList statusList,
        OxygenService oxygen,
        NeedsService needs,
        OutboundTickBuffer outbound,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        ICharacterChanges characters,
        PlayerDeathService death,
        CombatService hits,
        BoutService bouts,
        IMonsterPulses monsters)
    {
        _players = players;
        _simulation = simulation;
        _statusEffects = statusEffects;
        _needsStatuses = needsStatuses;
        _statusList = statusList;
        _oxygen = oxygen;
        _needs = needs;
        _outbound = outbound;
        _actorsByNetworkId = actorsByNetworkId;
        _characters = characters;
        _death = death;
        _hits = hits;
        _bouts = bouts;
        _monsters = monsters;
    }

    public void ProcessStatusPulsesLocked()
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
                    _bouts.SettleBoutPulseLocked(state, fighter, in pulse);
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
                _hits.QueueCombatHit(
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
                    _death.KillPlayerLocked(state, attackerNetId, deathPos, cause);
                    _hits.QueueCombatHit(deathPos, attackerNetId, victimNetId, 0f, 0f, false, true);
                }
            }
            else if (_simulation.TryGetNetworkIdentity(pulse.Target, out NetworkIdentity monsterNet))
            {
                HealthComponent hp = _simulation.Entities.GetHealth(pulse.Target);
                Vector2 mPos = _simulation.Entities.GetTransform(pulse.Target).Position;
                ulong attackerNetId = _simulation.TryGetNetworkIdentity(pulse.Caster, out NetworkIdentity caster) ? caster.NetworkId : 0UL;
                bool killed = hp.Current <= 0f;
                if (_players.TryGetByEntity(_simulation, pulse.Caster, out PlayerState? dotCaster))
                {
                    _monsters.Hurt(dotCaster, monsterNet.NetworkId, pulse.Applied, killed);
                }

                _hits.QueueCombatHit(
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
                        _monsters.Killed(dotCaster, monsterNet.NetworkId, mPos);
                    }
                    else if (_actorsByNetworkId.Remove(monsterNet.NetworkId, out NpcActorProfile meta))
                    {
                        _monsters.Died(meta.ArchetypeId, meta.HomePos); // ADR-126 D2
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
    public void QueueStatusEffectSyncLocked(PlayerState state)
    {
        if (!_statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer buffer))
        {
            return;
        }

        uint version = buffer.Version;
        int derived = _needsStatuses.Signature(state.Entity, _needs.Config);
        if (version == state.StatusSyncedVersion && derived == state.StatusSyncedDerived)
        {
            return;
        }

        // A change can add or remove a persisted effect (poison, bleeding, rested), so save the character with it.
        if (version != state.StatusSyncedVersion && state.StatusSyncedVersion != uint.MaxValue)
        {
            _characters.MarkDirty(state, inventoryChanged: false);
        }

        state.StatusSyncedVersion = version;
        state.StatusSyncedDerived = derived;
        OutboundBatch pending = _outbound.Pending;
        int offset = pending.StatusEntries.Count;
        _statusList.Collect(state.Entity, _needs.Config, pending.StatusEntries);
        pending.StatusSyncs.Add(new OutboundStatusSync(state.Session.ConnectionId, offset, pending.StatusEntries.Count - offset));
    }
}
