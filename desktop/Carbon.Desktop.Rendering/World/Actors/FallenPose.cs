// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Animation;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>The clip and time a monster was caught in when it died, so that it falls from what it was doing.</summary>
/// <param name="Clip">The clip.</param>
/// <param name="Time">Seconds into the clip, or its share when <paramref name="IsNormalized"/>.</param>
/// <param name="IsNormalized">Whether <paramref name="Time"/> is a share of the clip.</param>
internal readonly record struct FallenPose(string Clip, float Time, bool IsNormalized)
{
    /// <summary>
    /// Reads the pose off the last snapshot: the attack phase, the running strike, the stride, or else the idle pose. The
    /// choice is the one the live figure is drawn with.
    /// </summary>
    public static FallenPose Caught(in RemoteEntityView monster, CompiledVectorRig rig, ActorAnimationTracker animStates, float animTime, bool reduceMotion)
    {
        if (monster.Attack.IsActive)
        {
            string attackClip = MonsterAttackAnimator.ResolveClip(rig, monster.Attack.AttackKind);
            AttackPhaseMarks marks = rig.TryGetAnimation(attackClip, out CompiledVectorAnimation? animation)
                ? animation.PhaseMarks
                : AttackPhaseMarks.Default;
            return new FallenPose(attackClip, MonsterAttackAnimator.ToClipTime(monster.Attack.Phase, monster.Attack.PhaseProgress, in marks), true);
        }

        if (monster.AttackAnimRemaining > 0f)
        {
            float progress = 1f - Math.Clamp(monster.AttackAnimRemaining / MathF.Max(0.05f, monster.AttackAnimDuration), 0f, 1f);
            return new FallenPose(ActorClipResolver.ResolveMonsterFallbackClip(monster.ActiveActionKind), progress, true);
        }

        if (monster.Velocity.LengthSquared() > 9f)
        {
            LocomotionSample stride = animStates.Locomote(monster.NetworkId, rig, monster.Velocity, animTime);
            return new FallenPose(stride.Clip, stride.Time, false);
        }

        return new FallenPose("idle", reduceMotion ? 0f : animTime + (monster.NetworkId % 7 * 0.13f), false);
    }
}
