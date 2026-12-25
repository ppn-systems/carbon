// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.CompilerServices;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// The screen rectangles of one frame that no plate may cover, at most <see cref="Capacity"/>: head and chest of the hero,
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

    [InlineArray(Capacity)]
    private struct Rects
    {
        private RectangleF _first;
    }
}
