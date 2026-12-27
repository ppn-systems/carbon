// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>
/// The prints players, villagers and mounts leave in snow, sand and mud: a foot's every 14 units and a hoof's every 20,
/// left and right in turn, on one ring for all of them. The ground closes each in its own time, sooner while it rains or
/// snows, and a jump between two frames leaves no line. A print darkens and lights the ground it lies on, whatever its
/// colour. Allocation-free.
/// </summary>
internal sealed class PrintTrail
{
    public const int Most = 320;

    public const float Stride = 14f;

    public const float HoofStride = 20f;

    private const float SnowSeconds = 25f;
    private const float SnowingSeconds = 8f;
    private const float SandSeconds = 20f;
    private const float WetSandSeconds = 40f;
    private const float MudSeconds = 40f;
    private const float WashedSeconds = 10f;
    private const float Teleport = 48f;
    private const float Aside = 3f;
    private const float HoofAside = 5f;
    private const float Cell = PuddleSpot.Cell;

    // For each soil: the wall under the upper edge in deeper shade, the hollow and the lower edge lit. Over snow they are
    // its own shade by hue; over sand and mud they are thin, so that they take the colour of the ground under them.
    private static readonly PrintColours s_snow = new(new(0x56, 0x66, 0x9E, 245), new(0x74, 0x84, 0xB6, 240), FreshSnow.Light);
    private static readonly PrintColours s_sand = new(new(0x60, 0x3C, 0x1C, 110), new(0x70, 0x48, 0x24, 70), new(0xFF, 0xF4, 0xD4, 120));
    private static readonly PrintColours s_mud = new(new(0x0C, 0x14, 0x0A, 150), new(0x14, 0x1E, 0x10, 110), new(0xB4, 0xC8, 0xA0, 70));

    private readonly Print[] _prints = new Print[Most];
    private readonly Track[] _tracks = new Track[Walkers.Most];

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
        float snow = seconds / (falling ? SnowingSeconds : SnowSeconds);
        float sand = seconds / (falling ? WashedSeconds : (wetSand ? WetSandSeconds : SandSeconds));
        float mud = seconds / (falling ? WashedSeconds : MudSeconds);
        for (int i = 0; i < Most; i++)
        {
            float closed = _prints[i].Soil switch
            {
                Soil.Sand => sand,
                Soil.Mud => mud,
                Soil.None or Soil.Snow or _ => snow,
            };
            _prints[i].Left = MathF.Max(0f, _prints[i].Left - closed);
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

    public void Draw(GeometryBatch batch, in RectangleF view)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < Most; i++)
        {
            ref readonly Print print = ref _prints[i];
            if (print.Left <= 0f || !Shows(in view, print.At))
            {
                continue;
            }

            // Full for half its life, then the ground closes it.
            float shows = MathF.Min(1f, print.Left * 2f);
            PrintColours colours = print.Soil switch
            {
                Soil.Sand => s_sand,
                Soil.Mud => s_mud,
                Soil.None or Soil.Snow or _ => s_snow,
            };
            if (print.Hoof)
            {
                DrawHoof(batch, print.At, in colours, shows);
            }
            else
            {
                Row(batch, print.At, 2, colours.Wall.WithAlphaFactor(shows));
                Row(batch, print.At + new Vector2(0f, Cell), 2, colours.Hollow.WithAlphaFactor(shows));
                Row(batch, print.At + new Vector2(0f, 2f * Cell), 2, colours.Lip.WithAlphaFactor(shows));
            }
        }
    }

    // A shoe of three cells by two, open below.
    private static void DrawHoof(GeometryBatch batch, Vector2 at, in PrintColours colours, float shows)
    {
        Row(batch, at, 3, colours.Wall.WithAlphaFactor(shows));
        ColorRgba hollow = colours.Hollow.WithAlphaFactor(shows);
        Row(batch, at + new Vector2(0f, Cell), 1, hollow);
        Row(batch, at + new Vector2(2f * Cell, Cell), 1, hollow);
    }

    private static void Row(GeometryBatch batch, Vector2 at, int cells, ColorRgba colour) =>
        batch.FillRectangle(new RectangleF(at.X, at.Y, cells * Cell, Cell), colour);

    private static bool Shows(in RectangleF view, Vector2 at) =>
        at.X >= view.X - 4f && at.X <= view.X + view.Width + 4f && at.Y >= view.Y - 4f && at.Y <= view.Y + view.Height + 4f;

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
            _prints[this.Room(in view)] = new Print
            {
                At = WildPixels.Snap(at - new Vector2(half, 0f), Cell),
                Left = 1f,
                Soil = walker.Soil,
                Hoof = hoof,
            };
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
            float worth = print.Left + (Shows(in view, print.At) ? 1f : 0f);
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

    private readonly record struct PrintColours(ColorRgba Wall, ColorRgba Hollow, ColorRgba Lip);

    private struct Print
    {
        public Vector2 At;
        public float Left;
        public Soil Soil;
        public bool Hoof;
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
