// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.VectorArt.Animation;

/// <summary>
/// Rotates a bone-space point about the rig's foot point. Pure: the angle comes from <see cref="BonePose.TiltRadians"/>
/// and no state is held. A zero angle returns the offset unchanged, so untilted rigs produce identical output.
/// </summary>
internal static class RigTilt
{
    /// <summary>Rotates an offset from the foot point by <paramref name="radians"/>.</summary>
    public static Vector2 Rotate(Vector2 offset, float radians)
    {
        if (radians == 0f)
        {
            return offset;
        }

        float cos = MathF.Cos(radians);
        float sin = MathF.Sin(radians);
        return new Vector2((offset.X * cos) - (offset.Y * sin), (offset.X * sin) + (offset.Y * cos));
    }
}
