// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>The clip and time a monster was caught in when it died, so that it falls from what it was doing.</summary>
/// <param name="Clip">The clip.</param>
/// <param name="Time">Seconds into the clip, or its share when <paramref name="IsNormalized"/>.</param>
/// <param name="IsNormalized">Whether <paramref name="Time"/> is a share of the clip.</param>
internal readonly record struct FallenPose(string Clip, float Time, bool IsNormalized)
{
    /// <summary>
    /// Reads the pose off the last snapshot, <paramref name="height"/> off the ground: the clip the live figure is drawn
    /// with (<see cref="MonsterClip"/>), its walk turned into the stride.
    /// </summary>
    public static FallenPose Caught(in RemoteEntityView monster, CompiledVectorRig rig, FigureAnimator motion, float animTime, bool reduceMotion, float height, in Gait gait = default)
    {
        MonsterClip live = MonsterClip.Of(in monster, rig, animTime, height);
        if (live.Clip == MonsterClip.Walk && !live.IsNormalized)
        {
            LocomotionSample stride = motion.Walk(monster.NetworkId, rig, monster.Velocity, animTime, in gait);
            return new FallenPose(stride.Clip, stride.Time, false);
        }

        return new FallenPose(live.Clip, reduceMotion && !live.IsNormalized ? 0f : live.Time, live.IsNormalized);
    }
}
