// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// Paints a face laid out upright, turned with its head by whole quarters (ADR-206 D2): what is said to be above an eye
/// stays on the side of the hair. An upright head is painted exactly where it is said to be.
/// </summary>
/// <param name="batch">The frame's batch.</param>
/// <param name="turn">The turn of the head.</param>
/// <param name="from">A grid point of the upright layout.</param>
/// <param name="to">Where that point lies on the turned head, on the grid too.</param>
internal readonly struct FaceBrush(GeometryBatch batch, QuarterTurn turn, Vector2 from, Vector2 to)
{
    /// <summary>Fills a rectangle.</summary>
    public void Rectangle(Vector2 corner, Vector2 size, ColorRgba color)
    {
        Vector2 a = this.Place(corner);
        Vector2 b = this.Place(corner + size);
        Vector2 min = turn.Count == 0 ? a : Vector2.Min(a, b);
        Vector2 extent = turn.Count == 0 ? size : (turn.Count == 2 ? size : new Vector2(size.Y, size.X));
        batch.FillRectangle(new RectangleF(min.X, min.Y, extent.X, extent.Y), color);
    }

    /// <summary>Fills a circle.</summary>
    public void Circle(Vector2 center, float radius, ColorRgba color) => batch.FillCircle(this.Place(center), radius, color, 10);

    /// <summary>Draws a line.</summary>
    public void Line(Vector2 start, Vector2 end, ColorRgba color, float thickness) =>
        batch.DrawLine(this.Place(start), this.Place(end), color, thickness);

    private Vector2 Place(Vector2 upright) => turn.Count == 0 ? upright : to + turn.Apply(upright - from);
}
