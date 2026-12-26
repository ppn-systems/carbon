// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;

namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>
/// Render-side view of the server-authoritative attack phase most recently announced by <c>EntityAttackPhase</c>,
/// advanced locally between packets. Purely presentational: the client never resolves hits from it.
/// </summary>
/// <param name="AttackKind">Attack kind (<see cref="AttackKind"/>).</param>
/// <param name="Phase">Phase (<see cref="AttackPhase"/>).</param>
/// <param name="PhaseProgress">Locally advanced progress <c>[0, 1]</c> through the current phase.</param>
/// <param name="Target">Locked target / aim / landing point.</param>
/// <param name="Direction">Normalized facing direction.</param>
/// <param name="AreaRadius">Telegraph radius.</param>
/// <param name="HalfAngleRadians">Telegraph cone half-angle.</param>
/// <param name="Shape">Telegraph shape (<see cref="AttackAreaShape"/>).</param>
/// <param name="VisualVfxId">Optional Gigapack <see cref="VfxClipId"/> byte on phase start.</param>
/// <param name="PhaseSeconds">How long the current phase lasts as the server announced it; 0 when unknown.</param>
/// <param name="StrikeSeconds">How long ago the strike of this attack began, still counting once the phase has moved on;
/// <see langword="null"/> before it.</param>
public readonly record struct AttackPhaseView(
    AttackKind AttackKind,
    AttackPhase Phase,
    float PhaseProgress,
    Vector2 Target,
    Vector2 Direction,
    float AreaRadius,
    float HalfAngleRadians,
    AttackAreaShape Shape,
    byte VisualVfxId = 0,
    float PhaseSeconds = 0f,
    float? StrikeSeconds = null)
{
    // The half-angle of a full turn as it comes over the wire, a little short of pi.
    private const float AllRound = MathF.PI - 0.01f;

    /// <summary>Gets a value indicating whether an attack is in progress.</summary>
    public bool IsActive => this.Phase != AttackPhase.None;

    /// <summary>
    /// Gets whether this is a slam (ADR-158): a blow of the body all round. Nothing says so on the wire but the angle.
    /// </summary>
    public bool IsSlam => this.AttackKind == AttackKind.Melee && this.HalfAngleRadians >= AllRound;

    /// <summary>Gets the way this attack strikes, which names its pose.</summary>
    public BlowWay Way => this.AttackKind switch
    {
        AttackKind.Melee => this.IsSlam ? BlowWay.Slam : BlowWay.Swing,
        AttackKind.Projectile => BlowWay.Shot,
        AttackKind.Spell => BlowWay.Spell,
        AttackKind.Leap => BlowWay.Leap,
        _ => BlowWay.Swing,
    };

    /// <summary>Gets whether this shot is a fan, which reaches <see cref="HalfAngleRadians"/> to each side.</summary>
    public bool IsVolley => this.AttackKind == AttackKind.Projectile && this.HalfAngleRadians > 0f;
}
