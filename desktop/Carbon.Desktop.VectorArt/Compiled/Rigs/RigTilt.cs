// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.VectorArt.Compiled.Rigs;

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

        return Rotate(offset, MathF.Cos(radians), MathF.Sin(radians));
    }

    /// <summary>Rotates an offset by an angle whose cosine and sine are already computed.</summary>
    public static Vector2 Rotate(Vector2 offset, float cos, float sin) =>
        new((offset.X * cos) - (offset.Y * sin), (offset.X * sin) + (offset.Y * cos));
}
