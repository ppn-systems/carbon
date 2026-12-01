// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.VectorArt;

/// <summary>
/// Rotates a whole rig about its foot point for the duration of one <see cref="VectorRigRenderer.DrawEntityRig"/> call.
/// Every bone point is computed by a <c>Transform</c> helper that calls <see cref="Rotate"/>, so one scope tilts the rig
/// without threading an angle through every shape helper. The angle is thread-static and restored on exit, so nested or
/// later calls on the same thread see the previous value. A zero angle leaves every point untouched.
/// </summary>
internal static class RigTiltScope
{
    [ThreadStatic]
    private static float s_angleRadians;

    /// <summary>Sets the tilt for the current draw and returns the previous value for <see cref="Exit"/>.</summary>
    public static float Enter(float radians)
    {
        float previous = s_angleRadians;
        s_angleRadians = radians;
        return previous;
    }

    /// <summary>Restores the tilt saved by <see cref="Enter"/>.</summary>
    public static void Exit(float previous) => s_angleRadians = previous;

    /// <summary>Rotates an offset from the foot point by the active tilt; returns it unchanged when there is no tilt.</summary>
    public static Vector2 Rotate(Vector2 offset)
    {
        float angle = s_angleRadians;
        if (angle == 0f)
        {
            return offset;
        }

        float cos = MathF.Cos(angle);
        float sin = MathF.Sin(angle);
        return new Vector2((offset.X * cos) - (offset.Y * sin), (offset.X * sin) + (offset.Y * cos));
    }
}
