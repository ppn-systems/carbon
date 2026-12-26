// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>The corners of a circle of radius one, the one thing the frame's painter and the ground's baker share.</summary>
internal static class UnitCircle
{
    /// <summary>Returns <paramref name="count"/> corners, the first to the east, turning towards the south.</summary>
    public static Vector2[] Of(int count)
    {
        Vector2[] corners = new Vector2[count];
        float step = MathF.Tau / count;
        for (int i = 0; i < count; i++)
        {
            float a = i * step;
            corners[i] = new Vector2(MathF.Cos(a), MathF.Sin(a));
        }

        return corners;
    }
}
