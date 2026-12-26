// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// The prints players leave in the snow: one every 14 units, left and right in turn, on one ring for all of them. A print
/// fills in 25 s, in 8 s while it snows, and a jump between two frames leaves no line. Allocation-free.
/// </summary>
internal sealed class PrintTrail
{
    public const int Most = 96;

    public const float Stride = 14f;

    private const float FillSeconds = 25f;
    private const float SnowingFillSeconds = 8f;
    private const float Teleport = 48f;
    private const float Aside = 3f;
    private const float Cell = PuddleSpot.Cell;

    // The snow's own shade by hue: a hollow, its wall under the upper edge in deeper shade and its lower edge lit.
    private static readonly ColorRgba s_wall = new(0x56, 0x66, 0x9E, 245);
    private static readonly ColorRgba s_print = new(0x74, 0x84, 0xB6, 240);
    private static readonly ColorRgba s_lip = FreshSnow.Light;

    private readonly Print[] _prints = new Print[Most];
    private readonly Track[] _tracks = new Track[Walkers.Most];
    private int _next;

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

    /// <summary>Fills the old prints by <paramref name="seconds"/> and lays those the walkers have stepped since.</summary>
    public void Step(ReadOnlySpan<Walker> walkers, float seconds, bool snowing)
    {
        float filled = seconds / (snowing ? SnowingFillSeconds : FillSeconds);
        for (int i = 0; i < Most; i++)
        {
            _prints[i].Left = MathF.Max(0f, _prints[i].Left - filled);
        }

        for (int i = 0; i < _tracks.Length; i++)
        {
            _tracks[i].Seen = false;
        }

        for (int i = 0; i < walkers.Length; i++)
        {
            if (walkers[i].LeavesPrints)
            {
                this.Follow(in walkers[i]);
            }
        }

        // A walker that left the snow or the view starts anew when it comes back.
        for (int i = 0; i < _tracks.Length; i++)
        {
            _tracks[i].Used &= _tracks[i].Seen;
        }
    }

    public void Draw(GeometryBatch batch, in RectangleF view)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < Most; i++)
        {
            ref readonly Print print = ref _prints[i];
            if (print.Left <= 0f || print.At.X < view.X - 4f || print.At.X > view.X + view.Width + 4f
                || print.At.Y < view.Y - 4f || print.At.Y > view.Y + view.Height + 4f)
            {
                continue;
            }

            // Full for half its life, then the snow closes it.
            float shows = MathF.Min(1f, print.Left * 2f);
            batch.FillRectangle(new RectangleF(print.At.X, print.At.Y, 2f * Cell, Cell), s_wall.WithAlphaFactor(shows));
            batch.FillRectangle(new RectangleF(print.At.X, print.At.Y + Cell, 2f * Cell, Cell), s_print.WithAlphaFactor(shows));
            batch.FillRectangle(new RectangleF(print.At.X, print.At.Y + (2f * Cell), 2f * Cell, Cell), s_lip.WithAlphaFactor(shows));
        }
    }

    private void Follow(in Walker walker)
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

        Vector2 way = moved / length;
        float along = Stride - track.Walked;
        for (; along <= length; along += Stride)
        {
            track.Right = !track.Right;
            Vector2 at = track.Last + (way * along) + (new Vector2(-way.Y, way.X) * (track.Right ? Aside : -Aside));
            _prints[_next] = new Print { At = WildPixels.Snap(at - new Vector2(Cell, 0f), Cell), Left = 1f };
            _next = (_next + 1) % Most;
        }

        track.Walked = length - (along - Stride);
        track.Last = walker.Foot;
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

    private struct Print
    {
        public Vector2 At;
        public float Left;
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
