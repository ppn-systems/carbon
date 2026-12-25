// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>
/// The wakes of the nearest boats: a fixed table of marks that stay where the boat was and are gone after 0.9 s, so a turn
/// leaves a curve. It remembers; it draws nothing.
/// </summary>
internal sealed class BoatWake
{
    public const float Seconds = 0.9f;
    public const int Boats = 8;
    public const int Marks = 32;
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
    }

    /// <summary>Notes where the stern of a boat under way is; the boat left longest gives its place to a new one.</summary>
    public void Leave(ulong boat, Vector2 stern, Vector2 heading, float now)
    {
        int slot = this.SlotOf(boat);
        if (slot < 0)
        {
            slot = this.Free(now);
            _tracks[slot] = new Track { Used = true, Key = boat, Last = stern - (heading * Spacing) };
        }

        ref Track track = ref _tracks[slot];
        track.Seen = now;
        if (Vector2.DistanceSquared(track.Last, stern) < Spacing * Spacing)
        {
            return;
        }

        _marks[(slot * Marks) + track.Next] = new WakeMark(stern, heading, now);
        track.Next = (track.Next + 1) % Marks;
        track.Count = Math.Min(Marks, track.Count + 1);
        track.Last = stern;
    }

    /// <summary>Gets how many marks of a boat are still on the water, newest first through <see cref="Mark"/>.</summary>
    public int CountOf(ulong boat, float now)
    {
        int slot = this.SlotOf(boat);
        if (slot < 0)
        {
            return 0;
        }

        int count = 0;
        while (count < _tracks[slot].Count && now - this.At(slot, count).Born < Seconds)
        {
            count++;
        }

        return count;
    }

    /// <summary>Gets the <paramref name="index"/>-th newest mark of a boat.</summary>
    public WakeMark Mark(ulong boat, int index) => this.At(this.SlotOf(boat), index);

    private WakeMark At(int slot, int index) =>
        _marks[(slot * Marks) + ((_tracks[slot].Next - 1 - index + (Marks * 2)) % Marks)];

    private int SlotOf(ulong boat)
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

    private int Free(float now)
    {
        int oldest = 0;
        for (int i = 0; i < Boats; i++)
        {
            if (!_tracks[i].Used || now - _tracks[i].Seen >= Seconds)
            {
                return i;
            }

            oldest = _tracks[i].Seen < _tracks[oldest].Seen ? i : oldest;
        }

        return oldest;
    }
}
