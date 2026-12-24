// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// Fish in the shallows: dark shadows circling under the surface, darting from the player, and now and then one of them
/// jumping clear of the water.
/// </summary>
internal sealed class FishLife
{
    /// <summary>The most fish in view at once.</summary>
    public const int Max = 8;

    /// <summary>Seconds a jump lasts.</summary>
    public const float JumpSeconds = 0.45f;

    private const float JumpHeight = 14f;
    private const float Cell = 96f;
    private const float Spacing = 6.5f;
    private static readonly ColorRgba s_shadow = new(14, 58, 78, 90);
    private static readonly ColorRgba s_back = new(96, 148, 168);
    private static readonly ColorRgba s_belly = new(214, 236, 240);
    private static readonly ColorRgba s_splash = new(226, 244, 250, 210);

    private readonly WildSpots _spots = new(Max);
    private readonly StartleMemory _startle = new();
    private readonly Vector2[] _at = new Vector2[Max];
    private readonly Vector2[] _heading = new Vector2[Max];
    private int _swimming;

    /// <summary>Gets the size of a fish's loop, half its width: 15 to 30 units.</summary>
    public static float LoopRadius(uint seed) => 15f + (15f * AmbientAnimator.Hash01(seed, 41));

    /// <summary>Gets where a fish is on its loop and which way it swims.</summary>
    public static Vector2 Swim(Vector2 home, uint seed, float time, out Vector2 heading)
    {
        float turn = (seed & 1u) == 0 ? 1f : -1f;
        float angle = (AmbientAnimator.Hash01(seed, 42) * MathF.Tau) + (turn * time * (0.45f + (0.35f * AmbientAnimator.Hash01(seed, 43))));
        float radius = LoopRadius(seed);
        heading = new Vector2(-MathF.Sin(angle), MathF.Cos(angle) * 0.5f) * turn;
        return home + new Vector2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius * 0.5f);
    }

    /// <summary>Gets when jump number <paramref name="cycle"/> starts: 4 to 9 s after the one before.</summary>
    public static float JumpStart(int cycle) => (cycle * Spacing) + (2.5f * AmbientAnimator.Hash01(0x4A554Du, cycle));

    /// <summary>Gets the jump under way at <paramref name="time"/> and how far through it is, or false between jumps.</summary>
    public static bool TryGetJump(float time, out int cycle, out float progress)
    {
        cycle = (int)MathF.Floor(time / Spacing);
        for (int c = cycle; c >= cycle - 1; c--)
        {
            float age = time - JumpStart(c);
            if (age >= 0f && age < JumpSeconds)
            {
                cycle = c;
                progress = age / JumpSeconds;
                return true;
            }
        }

        progress = 0f;
        return false;
    }

    /// <summary>Finds the fish whose whole loop lies in shallow water around the view.</summary>
    public void Survey(ChunkWorld2D world, float tileSize, Vector2 min, Vector2 max)
    {
        _spots.Begin((min + max) * 0.5f);
        for (int cy = (int)MathF.Floor(min.Y / Cell); cy <= (int)MathF.Floor(max.Y / Cell); cy++)
        {
            for (int cx = (int)MathF.Floor(min.X / Cell); cx <= (int)MathF.Floor(max.X / Cell); cx++)
            {
                uint seed = WildGrid.Seed(cx, cy, 0x465348u);
                if (AmbientAnimator.Hash01(seed, 40) >= 0.6f)
                {
                    continue;
                }

                Vector2 home = WildGrid.Point(cx, cy, Cell, seed);
                float r = LoopRadius(seed) + 6f;
                if (Shallow(world, tileSize, home) &&
                    Shallow(world, tileSize, home + new Vector2(r, 0f)) && Shallow(world, tileSize, home - new Vector2(r, 0f)) &&
                    Shallow(world, tileSize, home + new Vector2(0f, r * 0.5f)) && Shallow(world, tileSize, home - new Vector2(0f, r * 0.5f)))
                {
                    _spots.Offer(home, seed);
                }
            }
        }
    }

    /// <summary>Forgets every fish.</summary>
    public void Clear()
    {
        _spots.Begin(Vector2.Zero);
        _swimming = 0;
    }

    /// <summary>Moves the fish and draws their shadows (on the water, under anything that stands).</summary>
    public void DrawShadows(GeometryBatch batch, ChunkWorld2D world, float tileSize, float time, Vector2 player, bool still)
    {
        float pixel = WildPixels.Of(batch);
        _swimming = _spots.Count;
        for (int i = 0; i < _swimming; i++)
        {
            WildSpot spot = _spots.Spots[i];
            Vector2 at = Swim(spot.Position, spot.Seed, time, out Vector2 heading);
            if (!still)
            {
                Vector2 dart = _startle.Offset(spot.Seed, at, player, time, 52f, 30f, 0.25f);
                if (dart != Vector2.Zero && Shallow(world, tileSize, at + dart))
                {
                    at += dart;
                    heading = dart;
                }
            }

            _at[i] = at;
            _heading[i] = heading;
            Silhouette(batch, at, heading, s_shadow, s_shadow, MathF.Sin((time * 9f) + i), pixel);
        }
    }

    /// <summary>Draws the fish that is jumping, and its splashes.</summary>
    public void DrawJump(GeometryBatch batch, float time)
    {
        if (_swimming == 0 || !TryGetJump(time, out int cycle, out float u))
        {
            return;
        }

        float pixel = WildPixels.Of(batch);
        int i = (int)(AmbientAnimator.Hash01(0x4A4D50u, cycle) * _swimming) % _swimming;
        float side = _heading[i].X >= 0f ? 1f : -1f;
        Vector2 from = _at[i];
        Vector2 at = from + new Vector2(side * (u - 0.5f) * 16f, -JumpHeight * MathF.Sin(u * MathF.PI));
        Vector2 slope = new(side, (u - 0.5f) * 2f);
        Silhouette(batch, at, slope, s_back, s_belly, 0f, pixel);

        // Water thrown up where it leaves and where it lands.
        float leave = u < 0.45f ? u / 0.45f : -1f;
        float land = u > 0.6f ? (u - 0.6f) / 0.4f : -1f;
        Splash(batch, from - new Vector2(side * 8f, 0f), leave, pixel);
        Splash(batch, from + new Vector2(side * 8f, 0f), land, pixel);
    }

    private static void Splash(GeometryBatch batch, Vector2 at, float age, float pixel)
    {
        if (age < 0f)
        {
            return;
        }

        ColorRgba color = new(s_splash.R, s_splash.G, s_splash.B, (byte)(s_splash.A * (1f - (age * 0.6f))));
        float spread = 3f + (age * 8f);
        float height = MathF.Sin(age * MathF.PI) * 6f;
        WildPixels.Box(batch, at + new Vector2(-spread, -height * 0.5f), 2f, 2f, color, pixel);
        WildPixels.Box(batch, at + new Vector2(spread, -height * 0.5f), 2f, 2f, color, pixel);
        WildPixels.Box(batch, at + new Vector2(0f, -height), 2f, 3f, color, pixel);
        WildPixels.Box(batch, at + new Vector2(0f, 2f), spread * 2f, pixel, color, pixel);
    }

    // A 12 x 4 fish along the nearer axis of its heading: head, body and a flicking tail.
    private static void Silhouette(GeometryBatch batch, Vector2 at, Vector2 heading, ColorRgba back, ColorRgba belly, float flick, float pixel)
    {
        bool sideways = MathF.Abs(heading.X) >= MathF.Abs(heading.Y);
        Vector2 ahead = sideways ? new Vector2(MathF.Sign(heading.X), 0f) : new Vector2(0f, MathF.Sign(heading.Y));
        Vector2 across = new(MathF.Abs(ahead.Y), MathF.Abs(ahead.X));
        Box(batch, at + (ahead * 1.5f), ahead, 7f, 4f, back, pixel);
        Box(batch, at + (ahead * 5.5f), ahead, 2f, 2f, back, pixel);
        Box(batch, at - (ahead * 3f) + (across * flick * 0.7f), ahead, 2f, 2f, back, pixel);
        Box(batch, at - (ahead * 5f) + (across * flick * 1.4f), ahead, 2f, 4f, back, pixel);
        if (belly.A != back.A || belly.R != back.R)
        {
            Box(batch, at + (ahead * 1.5f) + (across * pixel), ahead, 6f, pixel, belly, pixel);
        }
    }

    private static void Box(GeometryBatch batch, Vector2 centre, Vector2 ahead, float length, float girth, ColorRgba color, float pixel) =>
        WildPixels.Box(batch, centre, ahead.X != 0f ? length : girth, ahead.X != 0f ? girth : length, color, pixel);

    private static bool Shallow(ChunkWorld2D world, float tileSize, Vector2 position) =>
        WildGrid.BiomeAt(world, tileSize, position) == BiomeKind.ShallowWater;
}
