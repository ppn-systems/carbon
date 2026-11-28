// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Abstractions.World;

/// <summary>
/// Start of a server-authoritative attack phase dispatched as <c>EntityAttackPhase</c> (see ADR-013).
/// </summary>
/// <param name="NetworkId">Attacker network id.</param>
/// <param name="ServerTick">Tick the phase started.</param>
/// <param name="AttackKind">Attack kind byte (melee, projectile, spell, leap).</param>
/// <param name="Phase">Phase byte (none, windup, travel, active, recovery).</param>
/// <param name="Shape">Telegraph shape byte (circle, cone).</param>
/// <param name="Interrupted">Whether a none phase reports an interruption.</param>
/// <param name="TargetX">Locked target point X.</param>
/// <param name="TargetY">Locked target point Y.</param>
/// <param name="DirectionX">Facing X.</param>
/// <param name="DirectionY">Facing Y.</param>
/// <param name="AreaRadius">Telegraph radius.</param>
/// <param name="HalfAngleRadians">Cone half-angle.</param>
/// <param name="PhaseDurationTicks">Phase duration in ticks.</param>
/// <param name="Progress">Normalized whole-attack progress at phase start.</param>
public readonly record struct AttackPhaseSnapshot(
    ulong NetworkId,
    ulong ServerTick,
    byte AttackKind,
    byte Phase,
    byte Shape,
    bool Interrupted,
    float TargetX,
    float TargetY,
    float DirectionX,
    float DirectionY,
    float AreaRadius,
    float HalfAngleRadians,
    ushort PhaseDurationTicks,
    float Progress);
