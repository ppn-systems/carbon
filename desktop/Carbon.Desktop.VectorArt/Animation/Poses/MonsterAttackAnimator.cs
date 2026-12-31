// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Motion;

namespace Carbon.Desktop.VectorArt.Animation.Poses;

/// <summary>
/// Maps server attack phases onto monster rig clips: picks a clip for each way of striking
/// (the rig's <c>meleeClip</c> or <c>attack</c> swing, <c>attack_slam</c> slam, <c>attack_bow</c> / <c>attack_cast</c> shot,
/// <c>attack_spell</c> spell, <c>attack_leap</c> leap) and converts (phase, phase progress) into normalized clip time using the clip's
/// <see cref="AttackPhaseMarks"/>, so animation beats line up with the server timeline for any profile duration.
/// </summary>
public static class MonsterAttackAnimator
{
    /// <summary>Generic fallback attack clip present on every monster rig.</summary>
    public const string FallbackClip = "attack";

    /// <summary>
    /// Resolves the direction a monster rig faces: while a server attack phase is active the rig faces the attack's aim
    /// direction (a kiting archer that just backed off turns to shoot at its target instead of away from it); otherwise
    /// it keeps <paramref name="movementFacing"/>.
    /// </summary>
    /// <param name="attack">Replicated attack phase.</param>
    /// <param name="movementFacing">Facing derived from movement.</param>
    /// <returns>The facing direction to draw.</returns>
    public static Vector2 ResolveFacing(in AttackPhaseView attack, Vector2 movementFacing) =>
        attack.IsActive && attack.Direction.LengthSquared() > 1e-4f ? Vector2.Normalize(attack.Direction) : movementFacing;

    /// <summary>
    /// Resolves the clip a monster plays for <paramref name="way"/>. Every shipped rig has a clip of its own for each way
    /// it strikes; a mod's rig that lacks one plays <see cref="FallbackClip"/>.
    /// </summary>
    /// <param name="rig">Monster rig (its <see cref="CompiledVectorRig.MeleeClip"/> picks the swing's clip).</param>
    /// <param name="way">How the attack strikes.</param>
    /// <returns>A clip name the rig provides (or <see cref="FallbackClip"/>).</returns>
    public static string ResolveClip(CompiledVectorRig rig, BlowWay way)
    {
        ArgumentNullException.ThrowIfNull(rig);

        string preferred = way switch
        {
            BlowWay.Swing => rig.MeleeClip ?? FallbackClip,
            BlowWay.Slam => "attack_slam",
            BlowWay.Shot => DrawsBow(rig) ? "attack_bow" : "attack_cast",
            BlowWay.Spell => rig.TryGetAnimation("attack_spell", out _) ? "attack_spell" : "attack_cast",
            BlowWay.Leap => "attack_leap",
            _ => FallbackClip,
        };

        return rig.TryGetAnimation(preferred, out _) ? preferred : FallbackClip;
    }

    /// <summary>Gets whether <paramref name="rig"/> shoots with a bow: it has a clip for drawing one.</summary>
    /// <param name="rig">Monster rig.</param>
    public static bool DrawsBow(CompiledVectorRig rig)
    {
        ArgumentNullException.ThrowIfNull(rig);
        return rig.TryGetAnimation("attack_bow", out _);
    }

    /// <summary>Share of the wind-up after which a rig with <see cref="CompiledVectorRig.WindupTremble"/> trembles.</summary>
    public const float TrembleStart = 0.8f;

    /// <summary>
    /// Gets the horizontal tremble offset, in world units, of a rig at the end of its wind-up: zero before
    /// <see cref="TrembleStart"/>, then a fast shake that grows to <see cref="CompiledVectorRig.WindupTremble"/>.
    /// </summary>
    /// <param name="amplitude">Tremble amplitude in world units.</param>
    /// <param name="attack">Replicated attack phase.</param>
    /// <param name="animTime">Render clock in seconds (drives the shake, so it is deterministic).</param>
    /// <returns>Offset along X in world units.</returns>
    public static float WindupTrembleOffset(float amplitude, in AttackPhaseView attack, float animTime)
    {
        if (amplitude <= 0f || !attack.IsActive || attack.Phase != AttackPhase.Windup || attack.PhaseProgress <= TrembleStart)
        {
            return 0f;
        }

        float ramp = Math.Clamp((attack.PhaseProgress - TrembleStart) / (1f - TrembleStart), 0f, 1f);
        return amplitude * ramp * MathF.Sin(animTime * 70f);
    }

    /// <summary>
    /// Converts a server phase and local phase progress to normalized clip time.
    /// </summary>
    /// <param name="phase">Attack phase.</param>
    /// <param name="phaseProgress">Progress <c>[0, 1]</c> through the phase.</param>
    /// <param name="marks">Clip phase markers.</param>
    /// <returns>Normalized clip time <c>[0, 1]</c> (0 when no attack is running).</returns>
    public static float ToClipTime(AttackPhase phase, float phaseProgress, in AttackPhaseMarks marks)
    {
        float p = Math.Clamp(float.IsFinite(phaseProgress) ? phaseProgress : 0f, 0f, 1f);
        (float start, float end) = phase switch
        {
            AttackPhase.Windup => (0f, marks.WindupEnd),
            AttackPhase.Travel => (marks.WindupEnd, marks.TravelEnd),
            AttackPhase.Active => (marks.TravelEnd, marks.ActiveEnd),
            AttackPhase.Recovery => (marks.ActiveEnd, 1f),
            AttackPhase.None or _ => (0f, 0f),
        };

        return start + ((end - start) * p);
    }
}
