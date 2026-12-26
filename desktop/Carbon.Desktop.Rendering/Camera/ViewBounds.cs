// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.Camera;

/// <summary>
/// The part of the world a frame looks at, kept as its four edges: a rectangle of position and size does not give back the
/// same right edge in floating point.
/// </summary>
/// <param name="MinX">Left edge in world units.</param>
/// <param name="MinY">Top edge in world units.</param>
/// <param name="MaxX">Right edge in world units.</param>
/// <param name="MaxY">Bottom edge in world units.</param>
public readonly record struct ViewBounds(float MinX, float MinY, float MaxX, float MaxY)
{
    /// <summary>Gets the view as position and size, for what takes a rectangle.</summary>
    public RectangleF Rect => new(this.MinX, this.MinY, this.MaxX - this.MinX, this.MaxY - this.MinY);

    /// <summary>Gets the middle of the view.</summary>
    public Vector2 Centre => new((this.MinX + this.MaxX) * 0.5f, (this.MinY + this.MaxY) * 0.5f);

    /// <summary>Gets the edges of a rectangle, the far ones as position plus size.</summary>
    public static ViewBounds Of(in RectangleF area) => new(area.X, area.Y, area.X + area.Width, area.Y + area.Height);

    /// <summary>Gets the view with every edge pushed out by <paramref name="margin"/>.</summary>
    public ViewBounds Grown(float margin) => new(this.MinX - margin, this.MinY - margin, this.MaxX + margin, this.MaxY + margin);

    /// <summary>Whether a point lies in the view, edges included.</summary>
    public bool Holds(Vector2 place) => place.X >= this.MinX && place.X <= this.MaxX && place.Y >= this.MinY && place.Y <= this.MaxY;

    /// <summary>Whether a box given by its edges touches the view.</summary>
    public bool Overlaps(float left, float top, float right, float bottom) =>
        !(right < this.MinX || left > this.MaxX || bottom < this.MinY || top > this.MaxY);

    /// <summary>Whether something at <paramref name="place"/> that reaches <paramref name="margin"/> around it touches the view.</summary>
    public bool Reaches(Vector2 place, float margin) =>
        this.Overlaps(place.X - margin, place.Y - margin, place.X + margin, place.Y + margin);

    /// <summary>Whether any of a chunk is in the view.</summary>
    public bool Shows(Chunk2D chunk, float tileSize)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        chunk.GetBounds(tileSize, out float left, out float top, out float right, out float bottom);
        return this.Overlaps(left, top, right, bottom);
    }
}
