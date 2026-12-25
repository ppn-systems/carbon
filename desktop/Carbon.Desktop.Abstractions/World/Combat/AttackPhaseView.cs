// Copyright (c) 2026 PPN Systems. All rights reserved.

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
    /// <summary>Gets a value indicating whether an attack is in progress.</summary>
    public bool IsActive => this.Phase != AttackPhase.None;
}
