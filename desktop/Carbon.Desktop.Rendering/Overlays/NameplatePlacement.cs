// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// Places at most 64 plates so that no two shown ones overlap: in priority order, a plate that hits a placed one moves up
/// by its own height, at most twice, and is hidden after that. Fixed arrays; nothing allocates.
/// </summary>
internal sealed class NameplatePlacement
{
    /// <summary>Most plates placed in one frame.</summary>
    public const int Capacity = 64;

    private const int MaxSteps = 2;

    private readonly RectangleF[] _rects = new RectangleF[Capacity];
    private readonly float[] _distances = new float[Capacity];
    private readonly PlatePriority[] _priorities = new PlatePriority[Capacity];
    private readonly bool[] _shown = new bool[Capacity];
    private readonly float[] _lifts = new float[Capacity];
    private int _count;

    /// <summary>Gets how many plates were asked for this frame.</summary>
    public int Count => _count;

    /// <summary>Starts a new frame.</summary>
    public void Clear() => _count = 0;

    /// <summary>
    /// Asks for a place. Returns the slot, or -1 when all 64 are taken by plates that come before this one; when full, a
    /// plate that comes before the last one takes its slot.
    /// </summary>
    public int Add(in RectangleF rect, PlatePriority priority, float distanceSq)
    {
        int slot = _count;
        if (slot == Capacity)
        {
            slot = 0;
            for (int i = 1; i < Capacity; i++)
            {
                if (this.Precedes(slot, i))
                {
                    slot = i;
                }
            }

            if (priority > _priorities[slot] || (priority == _priorities[slot] && distanceSq >= _distances[slot]))
            {
                return -1;
            }
        }
        else
        {
            _count++;
        }

        _rects[slot] = rect;
        _priorities[slot] = priority;
        _distances[slot] = distanceSq;
        _shown[slot] = false;
        _lifts[slot] = 0f;
        return slot;
    }

    /// <summary>Decides for every plate whether it is shown and how far it moved up.</summary>
    public void Solve()
    {
        Span<int> order = stackalloc int[Capacity];
        for (int i = 0; i < _count; i++)
        {
            int at = i;
            while (at > 0 && this.Precedes(i, order[at - 1]))
            {
                order[at] = order[at - 1];
                at--;
            }

            order[at] = i;
        }

        for (int n = 0; n < _count; n++)
        {
            int slot = order[n];
            RectangleF rect = _rects[slot];
            for (int step = 0; step <= MaxSteps; step++)
            {
                RectangleF candidate = rect with { Y = rect.Y - (step * rect.Height) };
                if (this.IsFree(in candidate, order[..n]))
                {
                    _lifts[slot] = step * rect.Height;
                    _rects[slot] = candidate;
                    _shown[slot] = true;
                    break;
                }
            }
        }
    }

    /// <summary>Gets whether <paramref name="slot"/> is shown.</summary>
    public bool IsShown(int slot) => _shown[slot];

    /// <summary>Gets the place of a shown plate.</summary>
    public RectangleF RectOf(int slot) => _rects[slot];

    /// <summary>Gets how far up <paramref name="slot"/> moved.</summary>
    public float LiftOf(int slot) => _lifts[slot];

    private bool Precedes(int a, int b) =>
        _priorities[a] < _priorities[b] || (_priorities[a] == _priorities[b] && _distances[a] < _distances[b]);

    private bool IsFree(in RectangleF rect, ReadOnlySpan<int> earlier)
    {
        for (int i = 0; i < earlier.Length; i++)
        {
            int other = earlier[i];
            if (!_shown[other])
            {
                continue;
            }

            RectangleF placed = _rects[other];
            if (rect.X < placed.X + placed.Width && placed.X < rect.X + rect.Width &&
                rect.Y < placed.Y + placed.Height && placed.Y < rect.Y + rect.Height)
            {
                return false;
            }
        }

        return true;
    }
}
