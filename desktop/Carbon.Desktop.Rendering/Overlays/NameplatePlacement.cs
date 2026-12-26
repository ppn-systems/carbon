// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// Places at most 64 plates so that no two shown ones overlap and none covers what the frame reserves
/// (<see cref="OverlayReserve"/>). In priority order, each takes the best of its places (<see cref="PlatePlace"/>) its seat
/// allows; one with no free place is hidden, unless it must be shown. Fixed arrays; nothing allocates.
/// </summary>
internal sealed class NameplatePlacement
{
    /// <summary>Most plates placed in one frame.</summary>
    public const int Capacity = 64;

    private readonly RectangleF[] _rects = new RectangleF[Capacity];
    private readonly float[] _distances = new float[Capacity];
    private readonly float[] _feet = new float[Capacity];
    private readonly PlatePriority[] _priorities = new PlatePriority[Capacity];
    private readonly PlateSeat[] _seats = new PlateSeat[Capacity];
    private readonly bool[] _musts = new bool[Capacity];
    private readonly bool[] _shown = new bool[Capacity];
    private int _count;
    private OverlayScale _scale = OverlayScale.One;

    /// <summary>Gets how many plates were asked for this frame.</summary>
    public int Count => _count;

    /// <summary>Starts a new frame.</summary>
    public void Clear(OverlayScale scale)
    {
        _count = 0;
        _scale = scale;
    }

    /// <summary>
    /// Asks for a place. Returns the slot, or -1 when all 64 are taken by plates that come before this one; when full, a
    /// plate that comes before the last one takes its slot.
    /// </summary>
    /// <param name="own">The plate's own place over its head.</param>
    /// <param name="feetY">Screen y of its owner's feet.</param>
    /// <param name="priority">Who goes first.</param>
    /// <param name="distanceSq">Squared world distance to the hero, which orders equals.</param>
    /// <param name="seat">The place held so far.</param>
    /// <param name="mustShow">Whether it takes the last place when none is free: the target's and the hero's.</param>
    public int Add(in RectangleF own, float feetY, PlatePriority priority, float distanceSq, PlateSeat seat, bool mustShow = false)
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

        _rects[slot] = own;
        _feet[slot] = feetY;
        _priorities[slot] = priority;
        _distances[slot] = distanceSq;
        _seats[slot] = seat;
        _musts[slot] = mustShow;
        _shown[slot] = false;
        return slot;
    }

    /// <summary>Decides for every plate whether it is shown and where, <paramref name="dt"/> seconds after the last frame.</summary>
    public void Solve(in OverlayReserve reserve, float dt)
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
            RectangleF own = _rects[slot];
            PlateSeat seat = _seats[slot];
            PlatePlace first = PlatePlace.None;
            for (PlatePlace place = PlatePlace.Own; place <= PlatePlace.Below; place++)
            {
                RectangleF candidate = PlatePlaces.Rect(place, in own, _feet[slot], _scale);
                if (this.IsFree(in candidate, order[..n], in reserve))
                {
                    first = place;
                    break;
                }
            }

            bool keptFree = false;
            if (seat.Place != PlatePlace.None)
            {
                RectangleF kept = PlatePlaces.Rect(seat.Place, in own, _feet[slot], _scale);
                keptFree = this.IsFree(in kept, order[..n], in reserve);
            }

            seat = seat.Next(first, keptFree, dt);
            if (seat.Place == PlatePlace.None && _musts[slot])
            {
                seat = new PlateSeat(PlatePlace.Below, 0f);
            }

            _seats[slot] = seat;
            _shown[slot] = seat.Place != PlatePlace.None;
            if (_shown[slot])
            {
                _rects[slot] = PlatePlaces.Rect(seat.Place, in own, _feet[slot], _scale);
            }
        }
    }

    /// <summary>Gets whether <paramref name="slot"/> is shown.</summary>
    public bool IsShown(int slot) => _shown[slot];

    /// <summary>Gets the rectangle of a shown plate.</summary>
    public RectangleF RectOf(int slot) => _rects[slot];

    /// <summary>Gets the seat <paramref name="slot"/> holds after <see cref="Solve"/>.</summary>
    public PlateSeat SeatOf(int slot) => _seats[slot];

    private bool Precedes(int a, int b) =>
        _priorities[a] < _priorities[b] || (_priorities[a] == _priorities[b] && _distances[a] < _distances[b]);

    private bool IsFree(in RectangleF rect, ReadOnlySpan<int> earlier, in OverlayReserve reserve)
    {
        if (reserve.Touches(in rect))
        {
            return false;
        }

        for (int i = 0; i < earlier.Length; i++)
        {
            int other = earlier[i];
            if (_shown[other] && rect.Overlaps(_rects[other]))
            {
                return false;
            }
        }

        return true;
    }
}
