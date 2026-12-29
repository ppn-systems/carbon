// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Vertices;

namespace Carbon.Desktop.Tests;

/// <summary>The colour on top at a point of what a <see cref="HeadlessGeometry"/> queued, or zero for bare ground.</summary>
internal static class TopColour
{
    public static uint At(HeadlessGeometry geometry, Vector2 point)
    {
        ReadOnlySpan<VertexColor> vertices = geometry.Vertices;
        ReadOnlySpan<ushort> indices = geometry.Indices;
        uint top = 0U;
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            VertexColor a = vertices[indices[i]];
            VertexColor b = vertices[indices[i + 1]];
            VertexColor c = vertices[indices[i + 2]];
            if (Inside(point, new Vector2(a.Position.X, a.Position.Y), new Vector2(b.Position.X, b.Position.Y), new Vector2(c.Position.X, c.Position.Y)))
            {
                top = a.Color;
            }
        }

        return top;
    }

    private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float ab = Cross(b - a, p - a);
        float bc = Cross(c - b, p - b);
        float ca = Cross(a - c, p - c);
        return (ab > 0f && bc > 0f && ca > 0f) || (ab < 0f && bc < 0f && ca < 0f);
    }

    private static float Cross(Vector2 a, Vector2 b) => (a.X * b.Y) - (a.Y * b.X);
}
