// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>
/// Bone-space geometry shared by the painters of a posed rig.
/// </summary>
internal static class RigSpace
{
    /// <summary>The dark ink that outlines hair, faces and worn armour.</summary>
    internal static readonly ColorRgba Outline = new(20, 24, 36, 255);

    /// <summary>Places a design-space point on its posed bone, on screen.</summary>
    internal static Vector2 Transform(Vector2 local, Vector2 bonePivot, in BonePose bone, Vector2 origin, float sx, float sy) =>
        Transform(local, bonePivot, in bone, origin, sx, sy, MathF.Cos(bone.RotRad), MathF.Sin(bone.RotRad));

    /// <summary>As the other overload, with the bone rotation's cosine and sine already computed.</summary>
    internal static Vector2 Transform(
        Vector2 local,
        Vector2 bonePivot,
        in BonePose bone,
        Vector2 origin,
        float sx,
        float sy,
        float cosB,
        float sinB)
    {
        float lx = (local.X - bonePivot.X) * bone.ScaleX;
        float ly = (local.Y - bonePivot.Y) * bone.ScaleY;
        float rx = bonePivot.X + (lx * cosB) - (ly * sinB) + bone.Dx;
        float ry = bonePivot.Y + (lx * sinB) + (ly * cosB) + bone.Dy;
        return origin + RigTilt.Rotate(new Vector2(rx * sx, ry * sy), bone.TiltRadians);
    }
}
