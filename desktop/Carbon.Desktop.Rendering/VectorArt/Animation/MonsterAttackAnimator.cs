// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Rendering.VectorArt.Animation;

/// <summary>
/// Maps server attack phases onto monster rig clips: picks a distinct clip per attack kind
/// (<c>attack</c> / <c>attack_slam</c> melee, <c>attack_bow</c> / <c>attack_cast</c> shot, <c>attack_spell</c> spell,
/// <c>attack_leap</c> leap) and converts (phase, phase progress) into normalized clip time using the clip's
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
    /// Resolves the clip a monster plays for <paramref name="attackKind"/>, falling back to <see cref="FallbackClip"/>.
    /// </summary>
    /// <param name="rig">Monster rig.</param>
    /// <param name="archetypeId">Monster archetype id.</param>
    /// <param name="attackKind">Attack kind.</param>
    /// <returns>A clip name the rig provides (or <see cref="FallbackClip"/>).</returns>
    public static string ResolveClip(CompiledVectorRig rig, ushort archetypeId, AttackKind attackKind)
    {
        ArgumentNullException.ThrowIfNull(rig);

        string preferred = attackKind switch
        {
            AttackKind.Melee => archetypeId is WorldActorCatalog.RockGolem or WorldActorCatalog.CrimsonDemon or WorldActorCatalog.OrcWarlord or WorldActorCatalog.CrimsonOverlord or WorldActorCatalog.GlacialTitan ? "attack_slam" : FallbackClip,
            AttackKind.Projectile => rig.TryGetAnimation("attack_bow", out _) ? "attack_bow" : "attack_cast",
            AttackKind.Spell => rig.TryGetAnimation("attack_spell", out _) ? "attack_spell" : "attack_cast",
            AttackKind.Leap => "attack_leap",
            _ => FallbackClip,
        };

        return rig.TryGetAnimation(preferred, out _) ? preferred : FallbackClip;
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
