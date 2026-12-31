// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters.Face;

/// <summary>
/// Paints a face laid out upright, turned with its head by whole quarters (ADR-206 D2): what is said to be above an eye
/// stays on the side of the hair. A rectangle is laid on the pixel grid only after it is where it belongs, upright or
/// turned, so it sits by the cells of the head as closely one way as the other.
/// </summary>
/// <param name="batch">The frame's batch.</param>
/// <param name="turn">The turn of the head.</param>
/// <param name="from">A point of the upright layout, off the grid as the head has it.</param>
/// <param name="to">Where that point lies on the turned head.</param>
/// <param name="pixel">The side of a pixel of the grid.</param>
internal readonly struct FaceBrush(GeometryBatch batch, QuarterTurn turn, Vector2 from, Vector2 to, float pixel)
{
    /// <summary>Fills the pixels nearest to a rectangle given where it truly lies on the upright face.</summary>
    public void Rectangle(Vector2 corner, Vector2 size, ColorRgba color)
    {
        Vector2 a = this.Place(corner);
        Vector2 b = this.Place(corner + size);
        Vector2 min = Vector2.Min(a, b);
        Vector2 extent = (turn.Count & 1) == 0 ? size : new Vector2(size.Y, size.X);
        batch.FillRectangle(new RectangleF(this.Snap(min.X), this.Snap(min.Y), extent.X, extent.Y), color);
    }

    /// <summary>
    /// Fills a rectangle already on the grid of the upright face, which lies <paramref name="moved"/> off where it
    /// truly belongs: a turned face takes it from there.
    /// </summary>
    public void Laid(Vector2 corner, Vector2 size, Vector2 moved, ColorRgba color)
    {
        if (turn.Count == 0)
        {
            batch.FillRectangle(new RectangleF(corner.X, corner.Y, size.X, size.Y), color);
            return;
        }

        this.Rectangle(corner - moved, size, color);
    }

    /// <summary>Fills a circle.</summary>
    public void Circle(Vector2 center, float radius, ColorRgba color) => batch.FillCircle(this.Place(center), radius, color, 10);

    /// <summary>Draws a line.</summary>
    public void Line(Vector2 start, Vector2 end, ColorRgba color, float thickness) =>
        batch.DrawLine(this.Place(start), this.Place(end), color, thickness);

    private Vector2 Place(Vector2 upright) => turn.Count == 0 ? upright : to + turn.Apply(upright - from);

    private float Snap(float value) => MathF.Round(value / pixel) * pixel;
}
