// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>
/// The wakes of the nearest boats: a fixed table of marks that stay where the boat was and are gone after 1.4 s, so a turn
/// leaves a curve. They belong to the water, not to the boat. It remembers; it draws nothing.
/// </summary>
internal sealed class BoatWake
{
    public const float Seconds = 1.4f;
    public const int Boats = 8;
    public const int Marks = 48;
    private const float Spacing = 5f;

    private readonly WakeMark[] _marks = new WakeMark[Boats * Marks];
    private readonly Track[] _tracks = new Track[Boats];

    private struct Track
    {
        public bool Used;
        public ulong Key;
        public float Seen;
        public Vector2 Last;
        public int Next;
        public int Count;
        public float Travelled;
    }

    /// <summary>Gets or sets the point the wakes are seen from, which decides the boats that are near.</summary>
    public Vector2 Viewer { get; set; }

    /// <summary>
    /// Notes where the stern of a boat under way is. With the table full, a new boat takes the place of the farthest one if
    /// it is nearer than that, and leaves no mark otherwise.
    /// </summary>
    public void Leave(ulong boat, Vector2 stern, Vector2 heading, float beam, float now)
    {
        int slot = this.SlotOf(boat);
        if (slot < 0)
        {
            slot = this.Free(stern, now);
            if (slot < 0)
            {
                return;
            }

            _tracks[slot] = new Track { Used = true, Key = boat, Last = stern - (heading * Spacing) };
        }

        ref Track track = ref _tracks[slot];
        track.Seen = now;
        if (Vector2.DistanceSquared(track.Last, stern) < Spacing * Spacing)
        {
            return;
        }

        track.Travelled += Vector2.Distance(track.Last, stern);
        _marks[(slot * Marks) + track.Next] = new WakeMark(stern, heading, now, beam, track.Travelled);
        track.Next = (track.Next + 1) % Marks;
        track.Count = Math.Min(Marks, track.Count + 1);
        track.Last = stern;
    }

    /// <summary>
    /// Gets how many marks of one place in the table are still on the water, newest first through <see cref="MarkAt"/>.
    /// </summary>
    /// <param name="slot">A place below <see cref="Boats"/>, or -1 for none.</param>
    /// <param name="now">Render clock in seconds.</param>
    public int CountAt(int slot, float now)
    {
        if (slot < 0)
        {
            return 0;
        }

        int count = 0;
        while (count < _tracks[slot].Count && now - this.MarkAt(slot, count).Born < Seconds)
        {
            count++;
        }

        return count;
    }

    /// <summary>Gets how far the boat of a place in the table has gone since it took it.</summary>
    public float TravelledAt(int slot) => _tracks[slot].Travelled;

    /// <summary>Gets the <paramref name="index"/>-th newest mark of a place in the table.</summary>
    public WakeMark MarkAt(int slot, int index) =>
        _marks[(slot * Marks) + ((_tracks[slot].Next - 1 - index + (Marks * 2)) % Marks)];

    /// <summary>Gets the place a boat holds in the table, or -1.</summary>
    public int SlotOf(ulong boat)
    {
        for (int i = 0; i < Boats; i++)
        {
            if (_tracks[i].Used && _tracks[i].Key == boat)
            {
                return i;
            }
        }

        return -1;
    }

    // A place nobody uses or whose marks are all gone, else that of the farthest boat beyond the newcomer, else none.
    private int Free(Vector2 newcomer, float now)
    {
        int farthest = -1;
        float reach = Vector2.DistanceSquared(this.Viewer, newcomer);
        for (int i = 0; i < Boats; i++)
        {
            if (!_tracks[i].Used || now - _tracks[i].Seen >= Seconds)
            {
                return i;
            }

            float away = Vector2.DistanceSquared(this.Viewer, _tracks[i].Last);
            if (away > reach)
            {
                (farthest, reach) = (i, away);
            }
        }

        return farthest;
    }
}
