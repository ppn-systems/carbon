// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Progression;

/// <summary>Raises power and potential, and keeps the level changes of a tick until they can be told.</summary>
internal sealed class PowerAwardService
{
    private readonly WorldSimulation _simulation;
    private readonly CharacterProgressionService _progression;
    private readonly PlayerUpdateReplicator _updates;
    private readonly ulong _rate;
    private List<(ulong ConnectionId, Guid CharacterId, ulong Power)> _pendingLevelChanges = new(4);
    private List<(ulong ConnectionId, Guid CharacterId, ulong Power)> _dispatchLevelChanges = new(4);

    /// <summary>Initializes a new instance of the <see cref="PowerAwardService"/> class.</summary>
    public PowerAwardService(WorldSimulation simulation, CharacterProgressionService progression, PlayerUpdateReplicator updates, int rate = 1)
    {
        _rate = (ulong)Math.Max(1, rate);
        _simulation = simulation;
        _progression = progression;
        _updates = updates;
    }

    /// <summary>
    /// Grants a player the power and potential a feat pays, at the world's rate (ADR-202 D4). Call under the world lock.
    /// </summary>
    public void Grant(PlayerState state, ulong amount) => this.Add(state, this.Rated(amount), this.Rated(amount));

    /// <summary>
    /// Grants exactly <paramref name="amount"/>: what a command gives, and what a document already states at the world's
    /// rate. Call under the world lock.
    /// </summary>
    public void GrantAsStated(PlayerState state, ulong amount) => this.Add(state, amount, amount);

    /// <summary>
    /// Grants a player their share of a kill, with what their own gems add to power and to potential (ADR-198). Call under
    /// the world lock.
    /// </summary>
    public void GrantKill(PlayerState state, ulong amount) =>
        this.Add(state, this.Rated(state.Gains.Power(amount)), this.Rated(state.Gains.Potential(amount)));

    private ulong Rated(ulong amount) => amount <= ulong.MaxValue / _rate ? amount * _rate : ulong.MaxValue;

    private void Add(PlayerState state, ulong power, ulong potential)
    {
        if (power == 0UL && potential == 0UL)
        {
            return;
        }

        ulong oldPower = state.Power;
        int oldStage = _progression.Config.StagePower.GetEquivalentStage(oldPower);
        state.Power = state.Power <= ulong.MaxValue - power ? state.Power + power : ulong.MaxValue;
        state.Potential = state.Potential <= ulong.MaxValue - potential ? state.Potential + potential : ulong.MaxValue;

        bool brokeThrough = _progression.Config.PowerRealms.CrossedRealm(oldPower, state.Power, out _);
        if (brokeThrough)
        {
            state.HasLeveledUpPending = true;
        }

        int newStage = _progression.Config.StagePower.GetEquivalentStage(state.Power);
        if (brokeThrough || newStage > oldStage)
        {
            this.StageLevelChange(state);
            if (_simulation.Entities.HasTransform(state.Entity))
            {
                _updates.StageEquipment(state, _simulation.Entities.GetTransform(state.Entity).Position);
            }
        }

        state.IsStatsDirty = true;
        state.IsPersistenceDirty = true;
    }

    /// <summary>Holds a level change for the presence observer until the tick is dispatched.</summary>
    public void StageLevelChange(PlayerState state) =>
        _pendingLevelChanges.Add((state.Session.ConnectionId, state.SourceCharacter.Id, state.Power));

    /// <summary>Swaps the staged level changes into the set to dispatch. Call under the world lock.</summary>
    public void SwapLocked()
    {
        (_dispatchLevelChanges, _pendingLevelChanges) = (_pendingLevelChanges, _dispatchLevelChanges);
        _pendingLevelChanges.Clear();
    }

    /// <summary>Tells the presence observer the level changes of the dispatched tick. Call outside the world lock.</summary>
    public void DispatchLevelChanges(IPlayerPresenceObserver? presence)
    {
        if (presence is null || _dispatchLevelChanges.Count == 0)
        {
            _dispatchLevelChanges.Clear();
            return;
        }

        for (int i = 0; i < _dispatchLevelChanges.Count; i++)
        {
            (ulong connectionId, Guid characterId, ulong power) = _dispatchLevelChanges[i];
            presence.OnPlayerLevelChanged(connectionId, characterId, power);
        }

        _dispatchLevelChanges.Clear();
    }
}
