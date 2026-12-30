// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Attacks;

namespace Carbon.Abstractions.World.Snapshots.Combat;

/// <summary>
/// Start of a server-authoritative attack phase dispatched as <c>EntityAttackPhaseEvent</c> (see ADR-013).
/// </summary>
/// <param name="NetworkId">Attacker network id.</param>
/// <param name="AttackKind">Attack kind (melee, projectile, spell, leap).</param>
/// <param name="Phase">Phase (none, windup, travel, active, recovery).</param>
/// <param name="Shape">Telegraph shape (circle, cone).</param>
/// <param name="TargetX">Locked target point X.</param>
/// <param name="TargetY">Locked target point Y.</param>
/// <param name="DirectionX">Facing X.</param>
/// <param name="DirectionY">Facing Y.</param>
/// <param name="AreaRadius">Telegraph radius.</param>
/// <param name="HalfAngleRadians">Cone half-angle.</param>
/// <param name="PhaseDurationTicks">Phase duration in ticks.</param>
/// <param name="Progress">Normalized whole-attack progress at phase start.</param>
/// <param name="VisualVfxId">Optional Gigapack <see cref="VfxClipId"/> byte on phase start.</param>
public readonly record struct AttackPhaseSnapshot(
    ulong NetworkId,
    AttackKind AttackKind,
    AttackPhase Phase,
    AttackAreaShape Shape,
    float TargetX,
    float TargetY,
    float DirectionX,
    float DirectionY,
    float AreaRadius,
    float HalfAngleRadians,
    ushort PhaseDurationTicks,
    float Progress,
    byte VisualVfxId = 0);
