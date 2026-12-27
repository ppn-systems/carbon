// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>The light tint of the sky that wet paving gives back: pale blue, turned toward the hue of the hour.</summary>
internal static class SkyShine
{
    private static readonly Vector3 s_pale = new(0.86f, 0.93f, 1f);

    /// <summary>Gets the tint under the ambient light <paramref name="ambient"/>.</summary>
    public static Vector3 Of(Vector3 ambient)
    {
        float brightest = MathF.Max(0.001f, MathF.Max(ambient.X, MathF.Max(ambient.Y, ambient.Z)));
        return s_pale * Vector3.Lerp(Vector3.One, ambient / brightest, 0.5f);
    }
}
