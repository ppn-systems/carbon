// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// The screen rectangles of one frame that no plate may cover, at most <see cref="Capacity"/>: the whole figure of the hero,
/// the badge over the hero, the head of the target, mast and sail of the hero's boat. It holds them; it draws nothing.
/// </summary>
internal struct OverlayReserve
{
    /// <summary>Most rectangles held for one frame.</summary>
    public const int Capacity = 8;

    private Rects _rects;
    private int _count;

    /// <summary>Holds <paramref name="rect"/>; one without an area, or one too many, is not held.</summary>
    public void Add(in RectangleF rect)
    {
        if (_count < Capacity && rect.Width > 0f && rect.Height > 0f)
        {
            _rects[_count++] = rect;
        }
    }

    /// <summary>Gets whether <paramref name="rect"/> touches anything held.</summary>
    public readonly bool Touches(in RectangleF rect)
    {
        for (int i = 0; i < _count; i++)
        {
            if (rect.Overlaps(_rects[i]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets how far <paramref name="rect"/> must step to <paramref name="direction"/> (-1 or 1) to pass everything held that
    /// it touches; 0 when it touches nothing.
    /// </summary>
    public readonly float StepPast(in RectangleF rect, float direction)
    {
        float step = 0f;
        for (int i = 0; i < _count; i++)
        {
            if (rect.Overlaps(_rects[i]))
            {
                RectangleF held = _rects[i];
                step = MathF.Max(step, StepPast(in rect, in held, direction));
            }
        }

        return step;
    }

    /// <summary>Gets how far <paramref name="rect"/> must step to <paramref name="direction"/> to pass <paramref name="other"/>.</summary>
    public static float StepPast(in RectangleF rect, in RectangleF other, float direction) =>
        direction < 0f ? rect.X + rect.Width - other.X : other.X + other.Width - rect.X;

    [InlineArray(Capacity)]
    private struct Rects
    {
        private RectangleF _first;
    }
}
