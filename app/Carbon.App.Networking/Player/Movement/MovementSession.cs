// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Networking.Core;
using Carbon.Prediction.Reconciliation;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.App.Networking.Player.Movement;

/// <summary>
/// The local player's predicted movement: one step in its order, the jump that waits for a tick and the count of ticks.
/// </summary>
internal sealed class MovementSession
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalActionState _action;
    private readonly CorrectionReplay _replay;
    private readonly PaceForecast _forecast;
    private readonly MovementInput _input;
    private readonly FlightBody _body;

    private uint _clientTick;
    private bool _pendingJumpThisTick;
    private bool _wasStopped;

    /// <summary>Initializes a player at tick zero.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="avatar">The local avatar.</param>
    /// <param name="action">The player's pose, for the facing direction.</param>
    /// <param name="replay">The ticks the server has not acknowledged and its corrections.</param>
    /// <param name="forecast">What the next tick takes.</param>
    /// <param name="input">What the server hears of it.</param>
    /// <param name="body">Whether the hero is down or held by a war.</param>
    public MovementSession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalActionState action,
        CorrectionReplay replay,
        PaceForecast forecast,
        MovementInput input,
        FlightBody body)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _action = action ?? throw new ArgumentNullException(nameof(action));
        _replay = replay ?? throw new ArgumentNullException(nameof(replay));
        _forecast = forecast ?? throw new ArgumentNullException(nameof(forecast));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _body = body ?? throw new ArgumentNullException(nameof(body));
    }

    /// <summary>Holds a jump pressed this frame until the next simulation tick.</summary>
    public void QueueJump(bool jump) => _pendingJumpThisTick |= jump;

    /// <summary>Forgets the ticks of the world just left and counts from zero, as on entering a world.</summary>
    public void RestartLocked(float stamina)
    {
        _forecast.RestartLocked(stamina);
        _replay.Clear();
        _clientTick = 0U;
        _input.Restart();
    }

    /// <summary>Forgets the predicted ticks and any pressed jump, as on leaving a world.</summary>
    public void ResetLocked()
    {
        _replay.Clear();
        _pendingJumpThisTick = false;
        _wasStopped = false;
        _input.Halt();
    }

    /// <summary>
    /// Replays any correction, predicts the frame's movement and sends its input. The caller holds the world lock and
    /// has a world to predict in.
    /// </summary>
    public void StepLocked(double dt, Vector2 moveDir, bool sprint)
    {
        float fdt = (float)dt;
        _input.Elapse(fdt);
        this.NoticeStopLocked();
        _replay.ReplayLocked(fdt);
        Pace pace = _forecast.StepLocked(fdt, moveDir, sprint);

        WorldSimulation simulation = _world.Simulation!;
        if (simulation.Clock.PeekStepCount(dt) <= 0)
        {
            this.Face(moveDir, pace.IsMoving);
            _ = simulation.Update(dt);
            return;
        }

        bool jumpThisTick = !pace.IsHeld && !pace.IsAboard && _pendingJumpThisTick;
        _pendingJumpThisTick = false;

        JumpComponent preJump = simulation.Entities.TryGetComponent(_avatar.Entity, out JumpComponent existingJump)
            ? existingJump
            : default;
        uint preMask = simulation.Entities.HasCollider(_avatar.Entity)
            ? simulation.Entities.GetCollider(_avatar.Entity).Mask
            : uint.MaxValue;

        this.Face(moveDir, pace.IsMoving);
        if (pace.IsMoving || jumpThisTick)
        {
            simulation.EnqueueCommand(SimulationCommand.MoveInput(_avatar.Entity, moveDir, pace.Speed, jumpThisTick, pace.HullSpeed));
        }

        int ticks = simulation.Update(dt);
        if (ticks <= 0)
        {
            return;
        }

        this.Record(ticks, moveDir, in pace, jumpThisTick, preJump, preMask);
        _input.Offer(_clientTick, moveDir, pace.IsSprinting, jumpThisTick, pace.IsMoving);
    }

    // At the moment of a fall, or of a war's hold, what was pressed and predicted goes: the act, the jump and the steps.
    private void NoticeStopLocked()
    {
        bool stopped = _body.IsDown || _body.IsHeldByWar;
        if (stopped && !_wasStopped)
        {
            _pendingJumpThisTick = false;
            _action.DropAct();
            _replay.DiscardStepsLocked();
        }

        _wasStopped = stopped;
    }

    private void Face(Vector2 moveDir, bool isMoving)
    {
        if (isMoving && !_action.Action.IsActive)
        {
            _action.Facing = Vector2.Normalize(moveDir);
        }
    }

    // What a replay needs to take the ticks of this step again.
    private void Record(int ticks, Vector2 moveDir, in Pace pace, bool jump, JumpComponent preJump, uint preMask)
    {
        Vector2 position = _world.Simulation!.Entities.GetTransform(_avatar.Entity).Position;
        Vector2 velocity = _world.Simulation.Entities.HasVelocity(_avatar.Entity)
            ? _world.Simulation.Entities.GetVelocity(_avatar.Entity).Linear
            : Vector2.Zero;

        for (int t = 0; t < ticks; t++)
        {
            _clientTick++;
            _replay.Record(new PredictedTickRecord(
                _clientTick,
                moveDir,
                pace.FootSpeed,
                position,
                velocity,
                Jump: t == 0 && jump,
                HasPreJumpSnapshot: t == 0,
                PreJumpState: preJump,
                PreColliderMask: preMask,
                HullSpeed: pace.HullSpeed,
                RideSpeed: pace.RideSpeed,
                Unsaddled: pace.IsUnsaddled));
        }
    }
}
