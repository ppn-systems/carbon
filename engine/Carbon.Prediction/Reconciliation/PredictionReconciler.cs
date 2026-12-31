// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Primitives.Buffers;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.Movement;
using Carbon.Simulation.World;

namespace Carbon.Prediction.Reconciliation;

/// <summary>
/// Client-side prediction history buffer and authoritative server reconciler.
/// Rewinds and replays unacknowledged local ticks through the shared deterministic <see cref="IWorldPhysics2D"/>
/// whenever server authority diverges beyond threshold.
/// </summary>
public sealed class PredictionReconciler
{
    /// <summary>Squared speed in px/s below which a mover stands.</summary>
    private const float RestSpeedSquared = 1f;

    private readonly RingBuffer<PredictedTickRecord> _history;

    // Whether the newest tick the server is known to have processed stood still, and how far off its last state was.
    private bool _acknowledgedStill = true;
    private float _lastDistance;

    /// <summary>
    /// Gets the number of unacknowledged predicted ticks currently buffered.
    /// </summary>
    public int BufferedTickCount => _history.Count;

    /// <summary>
    /// Initializes a new instance of the <see cref="PredictionReconciler"/> class.
    /// </summary>
    /// <param name="capacity">Ring buffer capacity in ticks (rounded up to power of two, default 128).</param>
    public PredictionReconciler(int capacity = 128)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _history = new RingBuffer<PredictedTickRecord>(capacity);
    }

    /// <summary>
    /// Records the input and predicted outcome of a local client simulation tick.
    /// </summary>
    /// <param name="record">Predicted tick record.</param>
    public void RecordPredictedTick(in PredictedTickRecord record) => _history.PushBack(in record);

    /// <summary>
    /// Reconciles buffered local predictions against an authoritative server state snapshot for
    /// <paramref name="authoritativeTick"/>, replaying any newer unacknowledged ticks on mismatch.
    /// </summary>
    /// <param name="authoritativeTick">Tick acknowledged by the server.</param>
    /// <param name="authoritativePosition">Authoritative entity position at <paramref name="authoritativeTick"/>.</param>
    /// <param name="authoritativeVelocity">Authoritative entity linear velocity at <paramref name="authoritativeTick"/>.</param>
    /// <param name="simulation">Local world simulation hosting the predicted entity and physics provider.</param>
    /// <param name="localEntity">Local player entity handle.</param>
    /// <param name="errorThreshold">Maximum allowable position error before triggering rewind + replay.</param>
    /// <returns>The <see cref="ReconciliationOutcome"/>.</returns>
    public ReconciliationOutcome Reconcile(
        uint authoritativeTick,
        Vector2 authoritativePosition,
        Vector2 authoritativeVelocity,
        WorldSimulation simulation,
        Entity localEntity,
        float errorThreshold = 1.5f)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentOutOfRangeException.ThrowIfNegative(errorThreshold);

        if (!simulation.Entities.IsAlive(localEntity) || !simulation.Entities.HasTransform(localEntity))
        {
            return new ReconciliationOutcome(false, authoritativePosition, Vector2.Zero);
        }

        while (!_history.IsEmpty && _history[0].Tick < authoritativeTick)
        {
            _ = _history.TryPopFront(out _);
        }

        Vector2 currentPos = simulation.Entities.GetTransform(localEntity).Position;

        float previousDistance = _lastDistance;
        _lastDistance = Vector2.Distance(currentPos, authoritativePosition);
        if (_history.IsEmpty || _history[0].Tick != authoritativeTick)
        {
            // The tick is used up, so only a player who stands can tell a displacement from their own movement. While the
            // server is still coasting to where the client stopped, it closes in; a displacement does not.
            bool displaced = _lastDistance > errorThreshold
                && _lastDistance >= previousDistance - 0.1f
                && this.IsStanding(simulation, localEntity);
            return displaced
                ? this.Displace(simulation, localEntity, currentPos, authoritativePosition)
                : new ReconciliationOutcome(false, currentPos, Vector2.Zero);
        }

        PredictedTickRecord acknowledged = _history[0];
        _ = _history.TryPopFront(out _);
        _acknowledgedStill = IsStill(in acknowledged);

        float errorSq = Vector2.DistanceSquared(acknowledged.PredictedPosition, authoritativePosition);
        if (errorSq <= errorThreshold * errorThreshold)
        {
            return new ReconciliationOutcome(false, currentPos, Vector2.Zero);
        }

        // Misprediction detected: rewind to authoritative state and replay remaining unacknowledged ticks
        Vector2 oldPredictedPos = currentPos;
        Vector2 pos = authoritativePosition;
        Vector2 vel = authoritativeVelocity;

        float dt = simulation.Clock.DeltaTime;
        float drag = simulation.Entities.HasVelocity(localEntity) ? simulation.Entities.GetVelocity(localEntity).Drag : 0f;
        IWorldPhysics2D? physics = simulation.WorldPhysics;
        bool hasCol = simulation.Entities.HasCollider(localEntity);
        Collider2D col = hasCol ? simulation.Entities.GetCollider(localEntity) : default;
        bool hasJump = simulation.Entities.HasComponent<JumpComponent>(localEntity);
        JumpComponent jumpState = hasJump ? simulation.Entities.GetComponent<JumpComponent>(localEntity) : default;

        MoverState mover = new()
        {
            HasCollider = hasCol,
            Collider = col,
            Jump = jumpState,
            Velocity = vel,
            Afloat = !_history.IsEmpty && MovementSystem.IsAfloat(_history[0].HullSpeed, pos, physics),
        };

        bool jumped = false;
        for (int i = 0; i < _history.Count; i++)
        {
            ref PredictedTickRecord future = ref _history[i];
            if (i == 0 && future.HasPreJumpSnapshot)
            {
                mover.Jump = future.PreJumpState;
                if (hasCol)
                {
                    mover.Collider = mover.Collider with { Mask = future.PreColliderMask };
                }
            }

            MoveIntent intent = new(future.MoveDirection, future.Speed, future.Jump, future.HullSpeed);
            jumped |= MoveInputRule.Apply(in intent, pos, drag, physics, ref mover).Jumped;

            MoverBody body = new(mover.Collider, hasCol);
            _ = MovementSystem.StepSingle(
                ref pos,
                ref mover.Velocity,
                drag,
                in body,
                dt,
                physics,
                mover.Afloat);

            _ = JumpSystem.StepSingle(ref mover.Jump, ref mover.Collider, hasCol, dt);

            future = future with
            {
                PredictedPosition = pos,
                PredictedVelocity = mover.Velocity
            };
        }

        // A first jump may begin in the replay, and the component comes with it.
        if (hasJump || jumped)
        {
            simulation.Entities.SetComponent(localEntity, in mover.Jump);
        }

        if (hasCol)
        {
            simulation.Entities.GetCollider(localEntity) = mover.Collider;
        }

        if (simulation.Entities.HasVelocity(localEntity))
        {
            ref Velocity2D velocity = ref simulation.Entities.GetVelocity(localEntity);
            velocity.Linear = mover.Velocity;
            velocity.Afloat = mover.Afloat;
        }

        simulation.Place(localEntity, pos);
        return new ReconciliationOutcome(true, pos, oldPredictedPos - pos);
    }

    /// <summary>
    /// Records that the rider was thrown off, or may ride again, on every tick the server has not acknowledged yet
    /// (ADR-105 D4). The status reaches the client some ticks after the hit: replaying those ticks at the new speed
    /// makes the next correction the only one.
    /// </summary>
    /// <param name="unsaddled">Whether the rider is unsaddled.</param>
    public void SetUnsaddled(bool unsaddled)
    {
        for (int i = 0; i < _history.Count; i++)
        {
            ref PredictedTickRecord record = ref _history[i];
            record = record with { Unsaddled = unsaddled };
        }
    }

    /// <summary>
    /// Clears all buffered predicted tick records.
    /// </summary>
    public void Clear()
    {
        _history.Clear();
        _acknowledgedStill = true;
        _lastDistance = 0f;
    }

    private static bool IsStill(in PredictedTickRecord record) =>
        !record.Jump && (record.MoveDirection == Vector2.Zero || record.Speed <= 0f);

    private bool IsStanding(WorldSimulation simulation, Entity localEntity)
    {
        if (!_acknowledgedStill ||
            (simulation.Entities.HasVelocity(localEntity) &&
                simulation.Entities.GetVelocity(localEntity).Linear.LengthSquared() > RestSpeedSquared))
        {
            return false;
        }

        for (int i = 0; i < _history.Count; i++)
        {
            if (!IsStill(in _history[i]))
            {
                return false;
            }
        }

        return true;
    }

    private ReconciliationOutcome Displace(WorldSimulation simulation, Entity localEntity, Vector2 from, Vector2 to)
    {
        simulation.Place(localEntity, to);

        for (int i = 0; i < _history.Count; i++)
        {
            ref PredictedTickRecord record = ref _history[i];
            record = record with { PredictedPosition = to, PredictedVelocity = Vector2.Zero };
        }

        _lastDistance = 0f;
        return new ReconciliationOutcome(true, to, from - to);
    }
}
