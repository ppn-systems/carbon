// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Weathering.Trails;

/// <summary>
/// The prints players, villagers and mounts leave in snow, sand and mud: a foot's every 14 units and a hoof's every 20,
/// left and right in turn, on one ring for all of them. The ground closes each in its own time
/// (<see cref="PrintClosing"/>), and a jump between two frames leaves no line. Allocation-free.
/// </summary>
internal sealed class PrintTrail
{
    public const int Most = 320;

    public const float Stride = 14f;

    public const float HoofStride = 20f;

    private const float Teleport = 48f;
    private const float Aside = 3f;
    private const float HoofAside = 5f;
    private const float Cell = PuddleSpot.Cell;

    private readonly Print[] _prints = new Print[Most];
    private readonly Track[] _tracks = new Track[Walkers.Most];

    /// <summary>Gets the ring; a place with no life left holds nothing.</summary>
    public ReadOnlySpan<Print> Prints => _prints;

    /// <summary>Gets how many prints still show.</summary>
    public int Count
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Most; i++)
            {
                count += _prints[i].Left > 0f ? 1 : 0;
            }

            return count;
        }
    }

    public void Clear()
    {
        Array.Clear(_prints);
        Array.Clear(_tracks);
    }

    /// <summary>Closes the old prints by <paramref name="seconds"/> and lays those the walkers have stepped since.</summary>
    /// <param name="walkers">Who is in view.</param>
    /// <param name="seconds">Seconds since the last frame.</param>
    /// <param name="falling">Whether it rains, or snows where the snow lies.</param>
    /// <param name="wetSand">Whether the sand is still wet, and holds a print longer.</param>
    /// <param name="view">What is on screen: a full ring gives up a print outside it first.</param>
    public void Step(ReadOnlySpan<Walker> walkers, float seconds, bool falling, bool wetSand = false, RectangleF view = default)
    {
        for (int i = 0; i < Most; i++)
        {
            ref Print print = ref _prints[i];
            if (print.Left > 0f)
            {
                print = print with { Left = MathF.Max(0f, print.Left - (seconds / PrintClosing.Seconds(print.Soil, falling, wetSand))) };
            }
        }

        for (int i = 0; i < _tracks.Length; i++)
        {
            _tracks[i].Seen = false;
        }

        for (int i = 0; i < walkers.Length; i++)
        {
            if (walkers[i].LeavesPrints)
            {
                this.Follow(in walkers[i], in view);
            }
        }

        // A walker that left the soft ground or the view starts anew when it comes back.
        for (int i = 0; i < _tracks.Length; i++)
        {
            _tracks[i].Used &= _tracks[i].Seen;
        }
    }

    private void Follow(in Walker walker, in RectangleF view)
    {
        int slot = this.SlotOf(walker.Id);
        if (slot < 0)
        {
            return;
        }

        ref Track track = ref _tracks[slot];
        track.Seen = true;
        Vector2 moved = track.Used ? walker.Foot - track.Last : Vector2.Zero;
        float length = moved.Length();
        if (!track.Used || length > Teleport)
        {
            track = new Track { Id = walker.Id, Last = walker.Foot, Used = true, Seen = true };
            return;
        }

        if (length < 0.001f)
        {
            return;
        }

        bool hoof = walker.Tread == Tread.Hoof;
        float stride = hoof ? HoofStride : Stride;
        float aside = hoof ? HoofAside : Aside;
        float half = (hoof ? 1.5f : 1f) * Cell;
        Vector2 way = moved / length;
        float along = MathF.Max(0f, stride - track.Walked);
        for (; along <= length; along += stride)
        {
            track.Right = !track.Right;
            Vector2 at = track.Last + (way * along) + (new Vector2(-way.Y, way.X) * (track.Right ? aside : -aside));
            _prints[this.Room(in view)] = new Print(WildPixels.Snap(at - new Vector2(half, 0f), Cell), 1f, walker.Soil, hoof);
        }

        track.Walked = length - (along - stride);
        track.Last = walker.Foot;
    }

    // A free place on the ring; when it is full, that of the print nearest its end, one out of view before any in it.
    private int Room(in RectangleF view)
    {
        int best = 0;
        float least = float.MaxValue;
        for (int i = 0; i < Most; i++)
        {
            ref readonly Print print = ref _prints[i];
            if (print.Left <= 0f)
            {
                return i;
            }

            // What shows counts one whole life more than what does not: a life is at most one.
            float worth = print.Left + (print.ShowsIn(in view) ? 1f : 0f);
            if (worth < least)
            {
                (best, least) = (i, worth);
            }
        }

        return best;
    }

    private int SlotOf(ulong id)
    {
        int free = -1;
        for (int i = 0; i < _tracks.Length; i++)
        {
            if (_tracks[i].Used && _tracks[i].Id == id)
            {
                return i;
            }

            if (free < 0 && !_tracks[i].Used)
            {
                free = i;
            }
        }

        return free;
    }

    private struct Track
    {
        public ulong Id;
        public Vector2 Last;
        public float Walked;
        public bool Right;
        public bool Used;
        public bool Seen;
    }
}
