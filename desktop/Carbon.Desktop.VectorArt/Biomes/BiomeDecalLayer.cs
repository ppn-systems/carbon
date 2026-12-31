// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.VectorArt.Biomes;

/// <summary>A layer of small ground decals (tufts, pebbles, ripples ...) scattered over a biome's tiles.</summary>
/// <param name="Id">Layer name, for diagnostics.</param>
/// <param name="Chance">Chance (0..1) of each of up to <paramref name="MaxCount"/> stamps per tile.</param>
/// <param name="MaxCount">Maximum stamps per tile.</param>
/// <param name="Placement">Where the layer may be stamped.</param>
/// <param name="Jitter">Whether stamps move randomly inside the tile (else they stay where they were drawn).</param>
/// <param name="Variants">The drawings to pick from.</param>
/// <param name="Field">The patches the layer clusters in.</param>
public sealed record BiomeDecalLayer(
    string Id,
    float Chance,
    int MaxCount,
    BiomeDecalPlacement Placement,
    bool Jitter,
    BiomeDecalVariant[] Variants,
    BiomeDecalField Field = BiomeDecalField.None)
{
    /// <summary>Gets an empty layer list.</summary>
    public static BiomeDecalLayer[] None { get; } = [];

    /// <summary>Computes the 32x32 tile-space bounds of a set of shapes (outlines and stroke widths included).</summary>
    /// <param name="shapes">The shapes.</param>
    /// <returns>The variant with its bounds.</returns>
    public static BiomeDecalVariant Measure(CompiledVectorShape[] shapes)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        foreach (CompiledVectorShape s in shapes)
        {
            float pad = s.HasOutline ? s.OutlineThickness : 0f;
            switch (s.Kind)
            {
                case VectorShapeKind.Rect:
                    {
                        // Rotated rectangles: bound by the circle through their corners.
                        Vector2 centre = s.P0 + (s.P1 * 0.5f);
                        Vector2 half = MathF.Abs(s.RotRad) < 0.001f ? s.P1 * 0.5f : new Vector2(s.P1.Length() * 0.5f);
                        Grow(ref min, ref max, centre - half - new Vector2(pad), centre + half + new Vector2(pad));
                        break;
                    }

                case VectorShapeKind.Polygon when s.PolygonPoints is { } pts:
                    foreach (Vector2 p in pts)
                    {
                        Grow(ref min, ref max, p - new Vector2(pad), p + new Vector2(pad));
                    }

                    break;

                case VectorShapeKind.Capsule:
                case VectorShapeKind.Line:
                    {
                        Vector2 r = new((s.Thickness * 0.5f) + pad);
                        Grow(ref min, ref max, Vector2.Min(s.P0, s.P1) - r, Vector2.Max(s.P0, s.P1) + r);
                        break;
                    }

                case VectorShapeKind.Ring:
                    {
                        Vector2 r = new(s.P1.X + s.Thickness);
                        Grow(ref min, ref max, s.P0 - r, s.P0 + r);
                        break;
                    }

                case VectorShapeKind.Ellipse:
                case VectorShapeKind.Polygon:
                default:
                    {
                        Vector2 r = new(MathF.Max(s.P1.X, s.P1.Y) + pad);
                        Grow(ref min, ref max, s.P0 - r, s.P0 + r);
                        break;
                    }
            }
        }

        return shapes.Length == 0 ? new BiomeDecalVariant(shapes, Vector2.Zero, Vector2.Zero) : new BiomeDecalVariant(shapes, min, max);
    }

    private static void Grow(ref Vector2 min, ref Vector2 max, Vector2 lo, Vector2 hi)
    {
        min = Vector2.Min(min, lo);
        max = Vector2.Max(max, hi);
    }
}
