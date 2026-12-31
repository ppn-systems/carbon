// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters.Armor;

/// <summary>
/// Where the cloth of one cape lies this frame: its design points are swung about the joint of the two panels, carried by
/// the Cape bone and placed on the screen.
/// </summary>
internal readonly struct CapeSpace
{
    /// <summary>The height at which the lower panel hangs from the upper one, in design units.</summary>
    internal const float JointY = -13f;

    private readonly ShapePlacement _at;
    private readonly float _sin;
    private readonly float _cos;

    public CapeSpace(Vector2 pivot, in BonePose pose, Vector2 origin, float sx, float sy, float swing)
    {
        _at = new ShapePlacement(pivot, in pose, origin, sx, sy);
        (_sin, _cos) = MathF.SinCos(swing);
    }

    /// <summary>
    /// Puts points of the lower panel where they are on screen. Only what hangs below the joint swings: a point the two
    /// panels share stays with the shoulders, so the cloth does not tear there.
    /// </summary>
    public void Hang(Span<Vector2> points)
    {
        Vector2 joint = new(0f, JointY);
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 d = points[i] - joint;
            Vector2 swung = d.Y > 0f ? joint + new Vector2((d.X * _cos) - (d.Y * _sin), (d.X * _sin) + (d.Y * _cos)) : points[i];
            points[i] = _at.Place(swung);
        }
    }

    /// <summary>Puts points that stay with the shoulders where they are on screen.</summary>
    public void Lay(Span<Vector2> points)
    {
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = _at.Place(points[i]);
        }
    }

    /// <summary>Inks the edges of a shape, from the edge that starts at point <paramref name="first"/> on.</summary>
    public static void Outline(GeometryBatch batch, ReadOnlySpan<Vector2> points, ColorRgba ink, float width, int first = 0)
    {
        for (int i = first; i < points.Length; i++)
        {
            batch.DrawLine(points[i], points[(i + 1) % points.Length], ink, width);
        }
    }
}
