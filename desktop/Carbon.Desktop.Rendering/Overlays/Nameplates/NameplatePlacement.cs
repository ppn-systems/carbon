// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Overlays.Plates;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays.Nameplates;

/// <summary>
/// Places plates and heaps of loot names with air between them and clear of what the frame reserves
/// (<see cref="OverlayReserve"/>). In priority order, each takes the best of its places (<see cref="PlatePlace"/>) its seat
/// allows; one with no free place is hidden, unless it must be shown. Fixed arrays; nothing allocates.
/// </summary>
internal sealed class NameplatePlacement
{
    /// <summary>Most plates and heaps placed in one frame.</summary>
    public const int Capacity = 128;

    private readonly RectangleF[] _rects = new RectangleF[Capacity];
    private readonly float[] _distances = new float[Capacity];
    private readonly float[] _feet = new float[Capacity];
    private readonly PlatePriority[] _priorities = new PlatePriority[Capacity];
    private readonly PlateSeat[] _seats = new PlateSeat[Capacity];
    private readonly bool[] _musts = new bool[Capacity];
    private readonly bool[] _shown = new bool[Capacity];
    private readonly ulong[] _owners = new ulong[Capacity];
    private readonly PlateRoom _room = new();
    private int _count;
    private OverlayScale _scale = OverlayScale.One;

    /// <summary>Gets how many plates were asked for this frame.</summary>
    public int Count => _count;

    /// <summary>Starts a new frame.</summary>
    public void Clear(OverlayScale scale)
    {
        _count = 0;
        _scale = scale;
        _room.Clear(scale);
    }

    /// <summary>Holds the face of <paramref name="owner"/>, which other plates cover only when nothing else is left.</summary>
    public void AddFace(ulong owner, in RectangleF face) => _room.AddFace(owner, in face);

    /// <summary>
    /// Asks for a place. Returns the slot, or -1 when all <see cref="Capacity"/> are taken by plates that come before this one; when full, a
    /// plate that comes before the last one takes its slot.
    /// </summary>
    /// <param name="own">The plate's own place over its head.</param>
    /// <param name="feetY">Screen y of its owner's feet.</param>
    /// <param name="priority">Who goes first.</param>
    /// <param name="distanceSq">Squared world distance to the hero, which orders equals.</param>
    /// <param name="seat">The place held so far.</param>
    /// <param name="mustShow">Whether it takes the last place when none is free: the target's and the hero's.</param>
    /// <param name="owner">Whose face the plate may lie on.</param>
    public int Add(
        in RectangleF own, float feetY, PlatePriority priority, float distanceSq, PlateSeat seat, bool mustShow = false,
        ulong owner = 0UL)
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
        _owners[slot] = owner;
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

        _room.Keep(in reserve);
        for (int n = 0; n < _count; n++)
        {
            this.Seat(order[n], dt);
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

    // Gives one plate its place for this frame and takes that room.
    private void Seat(int slot, float dt)
    {
        RectangleF own = _rects[slot];
        PlateSeat seat = _seats[slot];
        PlatePlace first = this.Best(slot, in own, out RectangleF firstRect, out bool firstOnFace);

        bool keptFree = false;
        bool keptOnFace = false;
        RectangleF kept = default;
        if (seat.Place != PlatePlace.None)
        {
            keptFree = PlatePlaces.TryTake(seat.Place, in own, _feet[slot], _room, _scale, out kept);
            keptOnFace = keptFree && _room.CoversFace(in kept, _owners[slot]);
        }

        seat = seat.Next(first, keptFree, dt, firstOnFace, keptOnFace);
        RectangleF rect = seat.Place == first ? firstRect : kept;
        if (seat.Place == PlatePlace.None && _musts[slot])
        {
            seat = new PlateSeat(PlatePlace.Below, 0f);
            _ = PlatePlaces.TryTake(PlatePlace.Below, in own, _feet[slot], _room, _scale, out rect);
        }

        _seats[slot] = seat;
        _shown[slot] = seat.Place != PlatePlace.None;
        if (_shown[slot])
        {
            _rects[slot] = rect;
            _room.Take(in rect);
        }
    }

    // The best free place: the first in order that lies on no face, else the first that lies on one. Of the two sides of
    // the row, the nearer one.
    private PlatePlace Best(int slot, in RectangleF own, out RectangleF rect, out bool onFace)
    {
        PlatePlace best = PlatePlace.None;
        rect = default;
        onFace = false;
        int rank = int.MaxValue;
        float aside = float.MaxValue;
        for (PlatePlace place = PlatePlace.Own; place <= PlatePlace.Below; place++)
        {
            if (!PlatePlaces.TryTake(place, in own, _feet[slot], _room, _scale, out RectangleF candidate))
            {
                continue;
            }

            bool covers = _room.CoversFace(in candidate, _owners[slot]);
            int found = PlatePlaces.Rank(place, covers);
            float step = MathF.Abs(candidate.X - own.X);
            if (found < rank || (found == rank && step < aside))
            {
                (best, rect, onFace, rank, aside) = (place, candidate, covers, found, step);
            }
        }

        return best;
    }
}
