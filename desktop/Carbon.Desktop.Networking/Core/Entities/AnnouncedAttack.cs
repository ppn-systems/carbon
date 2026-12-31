// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Desktop.Abstractions.World.Combat;

namespace Carbon.Desktop.Networking.Core.Entities;

/// <summary>
/// The attack the server announced for one figure: its phase, its area and how long ago it struck. It takes the server's
/// numbers clamped and runs them down on the client's clock.
/// </summary>
internal sealed class AnnouncedAttack
{
    private float _elapsedSeconds;
    private float? _strikeSeconds;
    private float _areaRadius;
    private float _halfAngle;
    private AttackAreaShape _shape;
    private byte _visualVfxId;

    public AttackKind Kind { get; private set; }

    public AttackPhase Phase { get; private set; }

    /// <summary>Gets the seconds of the running phase.</summary>
    public float PhaseSeconds { get; private set; }

    public Vector2 Target { get; private set; }

    public Vector2 Direction { get; private set; }

    /// <summary>Takes an announced phase; <see langword="false"/> when it only says the aim of the running wind-up again.</summary>
    /// <param name="pkt">The announcement.</param>
    /// <param name="tickRate">Server ticks per second (0 is treated as 1).</param>
    /// <param name="attacker">Where the attacker stands, for a target that is not a place.</param>
    /// <param name="facing">Which way it faces, for a direction that is none.</param>
    public bool Announce(EntityAttackPhaseEvent pkt, ushort tickRate, Vector2 attacker, Vector2 facing)
    {
        Vector2 target = float.IsFinite(pkt.TargetX) && float.IsFinite(pkt.TargetY) ? new Vector2(pkt.TargetX, pkt.TargetY) : attacker;
        if (this.IsTheRunningWindup(pkt))
        {
            // The aim locked (ADR-158): the wind-up goes on, and the warning, the voice and the pose with it.
            this.Target = target;
            this.Direction = DirectionOf(pkt) ?? this.Direction;
            return false;
        }

        // A phase that follows one already shown starts from its beginning: Progress counts through the whole attack.
        bool followsOn = this.Phase != AttackPhase.None && pkt.Phase > this.Phase;

        this.Kind = pkt.AttackKind;
        this.Phase = pkt.Phase > AttackPhase.Recovery ? AttackPhase.None : pkt.Phase;
        this.PhaseSeconds = pkt.PhaseDurationTicks / (float)Math.Max((ushort)1, tickRate);

        // A phase that was already under way when it was sent starts the local clock there, so the telegraph lines up
        // with the server's (ADR-013 D2).
        _elapsedSeconds = !followsOn && float.IsFinite(pkt.Progress) ? Math.Clamp(pkt.Progress, 0f, 1f) * this.PhaseSeconds : 0f;

        // The strike is timed from here on by itself: its phase may be over after a single tick.
        _strikeSeconds = this.Phase switch
        {
            AttackPhase.Active => _elapsedSeconds,
            AttackPhase.Windup or AttackPhase.Travel => null,
            AttackPhase.None or AttackPhase.Recovery or _ => _strikeSeconds,
        };
        this.Target = target;
        this.Direction = DirectionOf(pkt) ?? facing;
        _areaRadius = float.IsFinite(pkt.AreaRadius) ? Math.Clamp(pkt.AreaRadius, 0f, 512f) : 0f;
        _halfAngle = float.IsFinite(pkt.HalfAngleRadians) ? Math.Clamp(pkt.HalfAngleRadians, 0f, MathF.PI) : 0f;
        _shape = pkt.Shape;
        _visualVfxId = (byte)pkt.VisualVfxId;
        return true;
    }

    // Progress counts through the whole attack, so the first word of a wind-up says 0 and a later one says more.
    private bool IsTheRunningWindup(EntityAttackPhaseEvent pkt) =>
        this.Phase == AttackPhase.Windup && pkt.Phase == AttackPhase.Windup && pkt.AttackKind == this.Kind && pkt.Progress > 0f;

    /// <summary>Gets the announced direction as a unit vector; <see langword="null"/> when it is none.</summary>
    public static Vector2? DirectionOf(EntityAttackPhaseEvent pkt)
    {
        Vector2 direction = new(pkt.DirectionX, pkt.DirectionY);
        return float.IsFinite(direction.X) && float.IsFinite(direction.Y) && direction.LengthSquared() > 1e-4f
            ? Vector2.Normalize(direction)
            : null;
    }

    /// <summary>Takes one frame; the phase holds its last pose until the next one is announced.</summary>
    public void Advance(float seconds)
    {
        if (_strikeSeconds is float sinceStrike)
        {
            _strikeSeconds = sinceStrike + seconds;
        }

        if (this.Phase != AttackPhase.None)
        {
            _elapsedSeconds = MathF.Min(this.PhaseSeconds, _elapsedSeconds + seconds);
        }
    }

    public AttackPhaseView View() => new(
        this.Kind,
        this.Phase,
        this.PhaseSeconds > 0f ? Math.Clamp(_elapsedSeconds / this.PhaseSeconds, 0f, 1f) : 1f,
        this.Target,
        this.Direction,
        _areaRadius,
        _halfAngle,
        _shape,
        _visualVfxId,
        this.PhaseSeconds,
        _strikeSeconds);
}
