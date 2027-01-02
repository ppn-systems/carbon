// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.VectorArt.Animation.Poses;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.App.Rendering.World.Actors.Badges;

/// <summary>
/// Which clip a living monster or pet is in, and where in it: its attack phase, else the running strike, else walking or
/// standing. The one choice for the live figure and for the pose a killed one falls from.
/// </summary>
/// <param name="Clip">The clip; a walk is still to be turned into a stride.</param>
/// <param name="Time">Seconds into the clip, or its share when <paramref name="IsNormalized"/>.</param>
/// <param name="IsNormalized">Whether <paramref name="Time"/> is a share of the clip.</param>
internal readonly record struct MonsterClip(string Clip, float Time, bool IsNormalized)
{
    /// <summary>The clip of a monster on the move.</summary>
    public const string Walk = "walk";

    /// <summary>The clip of one that lies hidden; it loops (ADR-227).</summary>
    public const string Hidden = "hidden";

    /// <summary>The clip it shows itself with, played once.</summary>
    public const string Emerge = "emerge";

    // Higher off the ground than this it does not walk.
    private const float AirborneHeight = 1.5f;

    /// <summary>Chooses the clip of <paramref name="monster"/> from its last snapshot.</summary>
    /// <param name="monster">The snapshot.</param>
    /// <param name="rig">Its rig, which names its attack clips.</param>
    /// <param name="animTime">The renderer's clock.</param>
    /// <param name="height">How high off the ground it is.</param>
    public static MonsterClip Of(in RemoteEntityView monster, CompiledVectorRig rig, float animTime, float height)
    {
        if (monster.Attack.IsActive)
        {
            // Server-authoritative phase timeline (ADR-013): a clip for the way it strikes, beats aligned to phase markers.
            string attackClip = MonsterAttackAnimator.ResolveClip(rig, monster.Attack.Way);
            AttackPhaseMarks marks = rig.TryGetAnimation(attackClip, out CompiledVectorAnimation? animation)
                ? animation.PhaseMarks
                : AttackPhaseMarks.Default;
            return new MonsterClip(attackClip, MonsterAttackAnimator.ToClipTime(monster.Attack.Phase, monster.Attack.PhaseProgress, in marks), true);
        }

        if (monster.AttackAnimRemaining > 0f)
        {
            float progress = 1f - Math.Clamp(monster.AttackAnimRemaining / MathF.Max(0.05f, monster.AttackAnimDuration), 0f, 1f);
            return new MonsterClip(MonsterAttackAnimator.FallbackClip, progress, true);
        }

        if ((monster.VisualEffects & ActorVisualEffectMask.Hidden) != 0 && rig.TryGetAnimation(Hidden, out _))
        {
            return new MonsterClip(Hidden, animTime + (monster.NetworkId % 7 * 0.13f), false);
        }

        if (rig.TryGetAnimation(Emerge, out CompiledVectorAnimation? emerge) && monster.EmergeSeconds < emerge.Duration)
        {
            return new MonsterClip(Emerge, monster.EmergeSeconds / emerge.Duration, true);
        }

        // Over 3 units a second, the measure of moving every figure uses.
        bool walking = height <= AirborneHeight && monster.Velocity.LengthSquared() > 9f;
        return new MonsterClip(walking ? Walk : "idle", animTime + (monster.NetworkId % 7 * 0.13f), false);
    }
}
