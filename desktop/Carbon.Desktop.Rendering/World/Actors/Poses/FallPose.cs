// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>Which way a killed body goes down and how it is seen doing it (ADR-179 D9).</summary>
internal static class FallPose
{
    /// <summary>Gets the fall of the rig's build for the side of the killing blow, <paramref name="progress"/> of the way down.</summary>
    public static PoseGesture Of(CompiledVectorRig rig, Vector2 facing, Vector2 blow, float progress) =>
        progress > 0f && rig.Build is { Gestures: { } gestures }
            ? new PoseGesture(Vector2.Dot(blow, facing) > 0.25f * facing.Length() ? gestures.FallenBack : gestures.FallenFront, progress)
            : default;

    /// <summary>
    /// Gets the side view a falling body is seen in: front and back say nothing of which way it fell. One that faced up or
    /// down keeps its back to where the blow drives it.
    /// </summary>
    public static Direction8 Profile(Vector2 facing, Vector2 blow)
    {
        float across = MathF.Abs(facing.X) > 0.3f ? facing.X : -blow.X;
        return across < 0f ? Direction8.West : Direction8.East;
    }
}
