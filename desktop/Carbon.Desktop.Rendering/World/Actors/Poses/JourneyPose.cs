// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>The pose of a traveller who prepares a journey (ADR-187 D5): the casting figure, held and breathing.</summary>
internal static class JourneyPose
{
    public const string Clip = "cast";

    private const float Held = 0.55f;
    private const float Breath = 0.06f;

    /// <summary>Gets whether the rig can stand so.</summary>
    public static bool Fits(CompiledVectorRig? rig) => rig is not null && rig.TryGetAnimation(Clip, out _);

    /// <summary>Gets where in the clip the figure is.</summary>
    public static float At(float time, bool reduceMotion) => reduceMotion ? Held : Held + (Breath * MathF.Sin(time * 3.2f));
}
