// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;

namespace Carbon.Graphics.Batching.Geometry;

/// <summary>
/// Splits a convex polygon into three horizontal bands (light top, middle, dark bottom) by clipping against two
/// horizontal lines. Every slice stays convex, so each one can be fanned with the existing convex fill path.
/// </summary>
internal static class ConvexBandClipper
{
    /// <summary>Largest polygon accepted by <see cref="Split"/>; two clips add at most two vertices and the buffers hold 16.</summary>
    public const int MaxInputVertices = 14;

    /// <summary>Scratch capacity each slice buffer must provide.</summary>
    public const int MaxOutputVertices = 16;

    /// <summary>
    /// Splits <paramref name="poly"/> into light (top), middle and dark (bottom) slices in screen space, where smaller Y is higher.
    /// </summary>
    /// <param name="poly">Convex polygon, at most <see cref="MaxInputVertices"/> vertices.</param>
    /// <param name="lightFrac">Fraction of the polygon height taken by the light band, measured from the top.</param>
    /// <param name="darkFrac">Fraction of the polygon height taken by the dark band, measured from the bottom.</param>
    /// <param name="light">Receives the light slice vertices.</param>
    /// <param name="mid">Receives the middle slice vertices.</param>
    /// <param name="dark">Receives the dark slice vertices.</param>
    /// <param name="lightCount">Number of valid vertices written to <paramref name="light"/>.</param>
    /// <param name="midCount">Number of valid vertices written to <paramref name="mid"/>.</param>
    /// <param name="darkCount">Number of valid vertices written to <paramref name="dark"/>.</param>
    public static void Split(
        ReadOnlySpan<Vector2> poly,
        float lightFrac,
        float darkFrac,
        Span<Vector2> light,
        Span<Vector2> mid,
        Span<Vector2> dark,
        out int lightCount,
        out int midCount,
        out int darkCount)
    {
        float top = poly[0].Y;
        float bottom = poly[0].Y;
        for (int i = 1; i < poly.Length; i++)
        {
            top = MathF.Min(top, poly[i].Y);
            bottom = MathF.Max(bottom, poly[i].Y);
        }

        float height = bottom - top;
        float lightLine = top + (height * lightFrac);
        float darkLine = bottom - (height * darkFrac);

        Span<Vector2> scratch = stackalloc Vector2[MaxOutputVertices];

        lightCount = ClipByY(poly, light, lightLine, keepAbove: true);
        darkCount = ClipByY(poly, dark, darkLine, keepAbove: false);
        int belowLightCount = ClipByY(poly, scratch, lightLine, keepAbove: false);
        midCount = ClipByY(scratch[..belowLightCount], mid, darkLine, keepAbove: true);
    }

    /// <summary>
    /// Appends the light, middle and dark bands of a convex polygon as flat-coloured fans. This is the single place that
    /// maps bands to colours; <see cref="GeometryBatch"/> and the tests both call it.
    /// </summary>
    /// <param name="poly">Convex polygon, at most <see cref="MaxInputVertices"/> vertices.</param>
    /// <param name="light">Colour of the top band.</param>
    /// <param name="mid">Colour of the middle band.</param>
    /// <param name="dark">Colour of the bottom band.</param>
    /// <param name="lightFrac">Fraction of the height taken by the top band.</param>
    /// <param name="darkFrac">Fraction of the height taken by the bottom band.</param>
    /// <param name="depth">Depth coordinate.</param>
    /// <param name="vertices">Vertex buffer; must have room for at least three times (polygon length + 2) more vertices.</param>
    /// <param name="vertexCount">Vertices already written; advanced by the number appended.</param>
    /// <param name="indices">Index buffer; must have room for at least nine times (polygon length + 2) more indices.</param>
    /// <param name="indexCount">Indices already written; advanced by the number appended.</param>
    public static void AppendBands(
        ReadOnlySpan<Vector2> poly,
        ColorRgba light,
        ColorRgba mid,
        ColorRgba dark,
        float lightFrac,
        float darkFrac,
        float depth,
        Span<VertexColor> vertices,
        ref int vertexCount,
        Span<ushort> indices,
        ref int indexCount)
    {
        Span<Vector2> lightPts = stackalloc Vector2[MaxOutputVertices];
        Span<Vector2> midPts = stackalloc Vector2[MaxOutputVertices];
        Span<Vector2> darkPts = stackalloc Vector2[MaxOutputVertices];

        Split(poly, lightFrac, darkFrac, lightPts, midPts, darkPts, out int lightCount, out int midCount, out int darkCount);

        AppendSlice(lightPts[..lightCount], light, depth, vertices, ref vertexCount, indices, ref indexCount);
        AppendSlice(midPts[..midCount], mid, depth, vertices, ref vertexCount, indices, ref indexCount);
        AppendSlice(darkPts[..darkCount], dark, depth, vertices, ref vertexCount, indices, ref indexCount);
    }

    /// <summary>Appends one convex slice as a fan of flat-coloured vertices. Slices with fewer than three points are skipped.</summary>
    private static void AppendSlice(
        ReadOnlySpan<Vector2> slice,
        ColorRgba color,
        float depth,
        Span<VertexColor> vertices,
        ref int vertexCount,
        Span<ushort> indices,
        ref int indexCount)
    {
        if (slice.Length < 3)
        {
            return;
        }

        ushort baseIndex = (ushort)vertexCount;
        uint packedColor = color.PackedValue;
        for (int i = 0; i < slice.Length; i++)
        {
            vertices[vertexCount++] = new VertexColor(slice[i].X, slice[i].Y, depth, packedColor);
        }

        for (ushort i = 1; i < (ushort)(slice.Length - 1); i++)
        {
            indices[indexCount++] = baseIndex;
            indices[indexCount++] = (ushort)(baseIndex + i);
            indices[indexCount++] = (ushort)(baseIndex + i + 1);
        }
    }

    /// <summary>
    /// Sutherland–Hodgman clip of a convex polygon against one horizontal line.
    /// </summary>
    /// <param name="src">Convex source polygon.</param>
    /// <param name="dst">Receives the clipped polygon.</param>
    /// <param name="y">Y coordinate of the clip line.</param>
    /// <param name="keepAbove">True keeps the points with smaller Y than the line (the top side in screen space); false keeps the points with larger Y.</param>
    /// <returns>Number of vertices written to <paramref name="dst"/>.</returns>
    private static int ClipByY(ReadOnlySpan<Vector2> src, Span<Vector2> dst, float y, bool keepAbove)
    {
        int count = 0;
        for (int i = 0; i < src.Length; i++)
        {
            Vector2 a = src[i];
            Vector2 b = src[(i + 1) % src.Length];
            bool aInside = keepAbove ? a.Y <= y : a.Y >= y;
            bool bInside = keepAbove ? b.Y <= y : b.Y >= y;

            if (aInside)
            {
                dst[count++] = a;
            }

            if (aInside != bInside)
            {
                float t = (y - a.Y) / (b.Y - a.Y);
                dst[count++] = Vector2.Lerp(a, b, t);
            }
        }

        return count;
    }
}
