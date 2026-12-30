// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>Which clip a pet's posture plays, in place of the one it would stand in.</summary>
internal static class PetPose
{
    /// <summary>The clip of a sitting pet.</summary>
    public const string Rest = "rest";

    /// <summary>The sitting pose seen in profile, for a figure that has one of its own.</summary>
    public const string RestSide = "rest_side";

    /// <summary>The clip of a pet shaking water off.</summary>
    public const string Shake = "shake";

    /// <summary>Gets the clip to draw for <paramref name="posture"/>, else <paramref name="standing"/>.</summary>
    /// <param name="standing">The clip the figure would be in.</param>
    /// <param name="posture">What the pet is doing.</param>
    /// <param name="rig">Its rig.</param>
    /// <param name="direction">The way it faces.</param>
    /// <param name="reduceMotion">Holds the sitting pose and leaves the shake out.</param>
    public static MonsterClip Over(MonsterClip standing, PetPosture posture, CompiledVectorRig rig, Direction8 direction, bool reduceMotion) => posture.Act switch
    {
        PetAct.Sits => new MonsterClip(SitsIn(rig, direction), reduceMotion ? 0f : posture.Seconds, false),
        PetAct.Shakes when !reduceMotion => new MonsterClip(Shake, Math.Clamp(posture.Seconds / PetPosture.ShakeSeconds, 0f, 1f), true),
        PetAct.None or PetAct.Shakes or PetAct.Glad => standing,
        _ => standing,
    };

    /// <summary>Gets the sitting clip of a rig seen the way it faces.</summary>
    public static string SitsIn(CompiledVectorRig rig, Direction8 direction) =>
        RigPoser.ViewOf(direction) == RigView.Side && rig.TryGetAnimation(RestSide, out _) ? RestSide : Rest;
}
