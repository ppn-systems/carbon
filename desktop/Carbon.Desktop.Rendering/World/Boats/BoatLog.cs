// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>
/// The voyages under way, one for every sailor on screen, in a fixed table: it measures distance, start, stop and turn
/// and notices who got in or out. A sailor it has not seen for a while is forgotten.
/// </summary>
internal sealed class BoatLog
{
    public const int Capacity = 64;
    private const float ForgottenAfter = 0.5f;
    private const float StirringThreshold = 10f;
    private const float UpSeconds = 0.25f;
    private const float TurnCosine = 0.94f;

    private readonly Entry[] _entries = new Entry[Capacity];

    private struct Entry
    {
        public bool Used;
        public ulong Key;
        public float Seen;
        public float Distance;
        public float Underway;
        public bool Moving;
        public float StartedAt;
        public float StoppedAt;
        public float TurnedAt;
        public float TurnSide;
        public Vector2 Heading;
        public CompiledRideArt? Boat;
        public bool Aboard;
        public float ChangedAt;
        public bool Leaving;
    }

    /// <summary>Notes a sailor this frame and gets what their boat has done.</summary>
    /// <param name="sailor">The sailor.</param>
    /// <param name="boat">The boat they are aboard, or <see langword="null"/>.</param>
    /// <param name="velocity">Their velocity.</param>
    /// <param name="now">Render clock in seconds.</param>
    public BoatRecord Note(ulong sailor, CompiledRideArt? boat, Vector2 velocity, float now)
    {
        int slot = this.SlotOf(sailor, now, out bool known);
        ref Entry entry = ref _entries[slot];
        if (!known)
        {
            entry = new Entry { Used = true, Key = sailor, Seen = now, StartedAt = -1f, StoppedAt = -1f, TurnedAt = -1f, ChangedAt = -1f, Aboard = boat is not null, Boat = boat };
        }

        float dt = Math.Clamp(now - entry.Seen, 0f, 0.1f);
        entry.Seen = now;
        if (entry.Aboard != (boat is not null))
        {
            entry.Aboard = boat is not null;
            entry.ChangedAt = now;
            entry.Leaving = boat is null;
        }

        entry.Boat = boat ?? entry.Boat;
        float speed = velocity.Length();
        bool moving = boat is not null && speed > StirringThreshold;
        if (moving)
        {
            Vector2 heading = velocity / speed;
            if (entry.Moving && Vector2.Dot(heading, entry.Heading) < TurnCosine)
            {
                entry.TurnSide = (entry.Heading.X * heading.Y) - (entry.Heading.Y * heading.X) >= 0f ? 1f : -1f;
                entry.TurnedAt = now;
            }

            entry.Heading = heading;
            entry.Distance += speed * dt;
        }

        if (moving != entry.Moving)
        {
            entry.Moving = moving;
            (entry.StartedAt, entry.StoppedAt) = moving ? (now, -1f) : (-1f, now);
        }

        float target = moving ? 1f : 0f;
        float rate = dt / (moving ? UpSeconds : BoatSway.SettleSeconds);
        entry.Underway = entry.Underway < target ? MathF.Min(target, entry.Underway + rate) : MathF.Max(target, entry.Underway - rate);
        return new BoatRecord(
            entry.Distance,
            entry.Underway,
            Age(entry.StartedAt, now),
            Age(entry.StoppedAt, now),
            Age(entry.TurnedAt, now),
            entry.TurnSide,
            entry.Boat,
            Age(entry.ChangedAt, now),
            entry.Leaving);
    }

    private static float Age(float since, float now) => since < 0f ? -1f : now - since;

    // The sailor's own entry, else one nobody uses, else the one seen longest ago.
    private int SlotOf(ulong key, float now, out bool known)
    {
        int free = -1;
        int oldest = 0;
        for (int i = 0; i < Capacity; i++)
        {
            ref Entry entry = ref _entries[i];
            bool gone = !entry.Used || now - entry.Seen > ForgottenAfter || now < entry.Seen;
            if (entry.Used && entry.Key == key)
            {
                known = !gone;
                return i;
            }

            if (gone && free < 0)
            {
                free = i;
            }

            oldest = entry.Seen < _entries[oldest].Seen ? i : oldest;
        }

        known = false;
        return free >= 0 ? free : oldest;
    }
}
