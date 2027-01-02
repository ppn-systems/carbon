// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.StatusEffects;
using Carbon.App.Networking.Core;
using Carbon.Prediction.Reconciliation;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.App.Networking.Player.Movement;

/// <summary>
/// Where the prediction meets the server's word: the ticks not yet acknowledged, the correction that replays them, and
/// the change of saddle that comes with new effects and replays them too.
/// </summary>
internal sealed class CorrectionReplay
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly PendingCorrection _correction;
    private readonly StatusEffectState _statusEffects;
    private readonly FlightBody _body;
    private readonly PredictionReconciler _reconciler = new(128);

    /// <summary>Initializes the replay with nothing recorded.</summary>
    public CorrectionReplay(
        ReplicatedWorld world,
        LocalAvatar avatar,
        PendingCorrection correction,
        StatusEffectState statusEffects,
        FlightBody body)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _correction = correction ?? throw new ArgumentNullException(nameof(correction));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _body = body ?? throw new ArgumentNullException(nameof(body));
    }

    /// <summary>Gets how many predicted ticks the server has not acknowledged yet.</summary>
    public int BufferedTickCount => _reconciler.BufferedTickCount;

    /// <summary>Drops every predicted tick.</summary>
    public void Clear() => _reconciler.Clear();

    /// <summary>
    /// Throws the prediction away and puts the hero where the server last had them, standing still: the server took none
    /// of the steps predicted since they fell. The caller holds the world lock and has a world to predict in.
    /// </summary>
    public void DiscardStepsLocked()
    {
        _reconciler.Clear();
        _avatar.VisualOffset = Vector2.Zero;
        if (_world.Simulation!.Entities.IsAlive(_avatar.Entity) && _world.Simulation.Entities.HasVelocity(_avatar.Entity))
        {
            _world.Simulation.Entities.GetVelocity(_avatar.Entity).Linear = Vector2.Zero;
        }

        _correction.Reopen();
    }

    /// <summary>Keeps a predicted tick until the server acknowledges it.</summary>
    public void Record(in PredictedTickRecord record) => _reconciler.RecordPredictedTick(in record);

    /// <summary>Takes the server's new effect list; a change of saddle replays the unacknowledged ticks at the new speed.</summary>
    public void ApplyStatusEffects(LocalStatusEffect[] effects)
    {
        lock (_world.Gate)
        {
            bool unsaddled = _statusEffects.HasUnsaddled(effects);
            if (unsaddled != _statusEffects.IsUnsaddled)
            {
                _reconciler.SetUnsaddled(unsaddled); // ADR-105 D4: replay the unacknowledged ticks at the new speed
            }

            _statusEffects.Effects = effects;
        }
    }

    /// <summary>
    /// Fades what is left of the last correction and replays one that waits. The caller holds the world lock and has a
    /// world to predict in.
    /// </summary>
    public void ReplayLocked(float fdt)
    {
        _avatar.VisualOffset = VisualErrorSmoother.Decay(_avatar.VisualOffset, fdt);

        if (!_correction.IsPending || !_world.Simulation!.Entities.IsAlive(_avatar.Entity))
        {
            return;
        }

        ReconciliationOutcome result = _reconciler.Reconcile(
            _correction.AckTick,
            _correction.Position,
            _correction.Velocity,
            _world.Simulation,
            _avatar.Entity,
            errorThreshold: 2.0f);

        // Long-distance teleports (/tp) snap cleanly rather than visually gliding across chunks.
        float snapSquared = _avatar.TileSize * _avatar.TileSize * 4f;
        if (result.WasCorrected)
        {
            _world.Simulation.Entities.GetTransform(_avatar.Entity).Position = result.CorrectedPosition;
            _avatar.VisualOffset = result.VisualErrorOffset.LengthSquared() > snapSquared
                ? Vector2.Zero
                : _avatar.VisualOffset + result.VisualErrorOffset;
        }
        else
        {
            ref Transform2D tr = ref _world.Simulation.Entities.GetTransform(_avatar.Entity);
            if (Vector2.DistanceSquared(tr.Position, _correction.Position) > snapSquared)
            {
                tr.Position = _correction.Position;
                _avatar.VisualOffset = Vector2.Zero;
                _world.Simulation.EnqueueCommand(SimulationCommand.Teleport(_avatar.Entity, _correction.Position));
            }
        }

        // One who lies does not glide to where the server has them.
        if (_body.IsDown)
        {
            _avatar.VisualOffset = Vector2.Zero;
        }

        _correction.Consume();
        if (_body.IsFlying)
        {
            _body.SyncPhysicsLocked();
        }
    }
}
