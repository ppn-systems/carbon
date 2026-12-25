// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Arenas;

/// <summary>
/// A true circle built from art pixels on the world grid (docs/art/look.md rules 1 and 4): a trodden line two pixels wide
/// with short chalk strokes, lit from the upper left. Every cell's centre lies within one art pixel of the radius. The
/// cells are worked out once for a centre and radius and kept in runs, each tagged with the arc segment it lies in, so a
/// frame draws any part of the circle without allocating.
/// </summary>
internal sealed class GroundRingShape
{
    public const int Segments = 96;

    private const float StrokeLength = 9f;
    private const float GapLength = 6f;

    // Toward the light: up and to the left.
    private static readonly Vector2 s_light = Vector2.Normalize(new Vector2(-1f, -1f));

    private RingRun[] _runs = new RingRun[2048];
    private Vector2 _centre;
    private float _radius;
    private float _pixel;

    public int Count { get; private set; }

    public ReadOnlySpan<RingRun> Runs => _runs.AsSpan(0, this.Count);

    /// <summary>Gets the art pixel the cells were built for, in world units.</summary>
    public float Pixel => _pixel;

    /// <summary>Gets the middle angle of a segment (screen space: zero is east, a quarter turn is south).</summary>
    public static float AngleOf(int segment) => (segment + 0.5f) * MathF.Tau / Segments;

    /// <summary>Gets the smallest turn between two angles, 0 to half a turn.</summary>
    public static float Turn(float a, float b)
    {
        float turn = MathF.Abs(a - b) % MathF.Tau;
        return turn > MathF.PI ? MathF.Tau - turn : turn;
    }

    /// <summary>Builds the circle unless it is the one already held.</summary>
    public void Build(Vector2 centre, float radius, float pixel)
    {
        if (centre == _centre && radius == _radius && pixel == _pixel)
        {
            return;
        }

        _centre = centre;
        _radius = radius;
        _pixel = pixel;
        this.Count = 0;

        float r = radius / pixel;
        Vector2 middle = centre / pixel;
        int reach = (int)MathF.Ceiling(r) + 2;
        int firstRow = (int)MathF.Floor(middle.Y) - reach;
        int lastRow = (int)MathF.Floor(middle.Y) + reach;
        for (int row = firstRow; row <= lastRow; row++)
        {
            float dy = row + 0.5f - middle.Y;
            float outer = ((r + 1f) * (r + 1f)) - (dy * dy);
            if (outer < 0f)
            {
                continue;
            }

            float wide = MathF.Sqrt(outer);
            float inner = ((r - 1f) * (r - 1f)) - (dy * dy);
            float narrow = inner > 0f ? MathF.Sqrt(inner) : -1f;
            int left = (int)MathF.Ceiling(middle.X - wide - 0.5f);
            int right = (int)MathF.Floor(middle.X + wide - 0.5f);
            if (narrow < 0f)
            {
                this.AddSpan(middle, r, left, right, row);
                continue;
            }

            this.AddSpan(middle, r, left, (int)MathF.Ceiling(middle.X - narrow - 0.5f) - 1, row);
            this.AddSpan(middle, r, (int)MathF.Floor(middle.X + narrow - 0.5f) + 1, right, row);
        }
    }

    // Merges the cells of one side of a row into runs of one material and segment.
    private void AddSpan(Vector2 middle, float r, int from, int to, int row)
    {
        int start = from;
        RingCell cell = default;
        int segment = -1;
        for (int column = from; column <= to; column++)
        {
            (RingCell next, int at) = CellAt(new Vector2(column + 0.5f, row + 0.5f) - middle, r);
            if (segment >= 0 && (next != cell || at != segment))
            {
                this.Add(new RingRun(start, row, (short)(column - start), (byte)segment, cell));
                start = column;
            }

            cell = next;
            segment = at;
        }

        if (segment >= 0)
        {
            this.Add(new RingRun(start, row, (short)(to + 1 - start), (byte)segment, cell));
        }
    }

    private static (RingCell Cell, int Segment) CellAt(Vector2 offset, float r)
    {
        float angle = MathF.Atan2(offset.Y, offset.X);
        angle = angle < 0f ? angle + MathF.Tau : angle;
        int segment = Math.Min(Segments - 1, (int)(angle / MathF.Tau * Segments));
        float along = angle * r;
        if (along % (StrokeLength + GapLength) >= StrokeLength)
        {
            return (RingCell.Soil, segment);
        }

        // The chalk is the half of the line that faces the light; its shade falls on the other half.
        bool outside = offset.LengthSquared() >= r * r;
        bool outwardLit = Vector2.Dot(offset, s_light) > 0f;
        return (outside == outwardLit ? RingCell.Chalk : RingCell.Shade, segment);
    }

    private void Add(RingRun run)
    {
        if (this.Count == _runs.Length)
        {
            Array.Resize(ref _runs, _runs.Length * 2);
        }

        _runs[this.Count++] = run;
    }
}
