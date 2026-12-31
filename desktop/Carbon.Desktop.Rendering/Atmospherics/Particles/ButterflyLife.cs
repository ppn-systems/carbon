// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics.Weather;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>
/// Butterflies by day over the plains, blossom woods and jungle: two small wings beating, wandering about a place of
/// their own and darting off when the player walks up.
/// </summary>
internal sealed class ButterflyLife
{
    /// <summary>The most butterflies abroad at once.</summary>
    public const int Max = 10;

    /// <summary>Seconds a wing beat holds one pose.</summary>
    public const float BeatSeconds = 0.11f;

    private const float Cell = 150f;
    private static readonly ColorRgba[] s_wings = [new(242, 201, 76), new(240, 138, 176), new(143, 208, 240)];

    // Both wings as runs of art pixels about the body column 0: the fore wings in the light value and the hind wings in the
    // darker one, spread when open and half folded upward when the beat closes them. Too small for an outline.
    private static readonly (sbyte Column, sbyte Row, sbyte Length, bool Lit)[] s_open =
        [(-3, -2, 2, true), (2, -2, 2, true), (-3, -1, 3, true), (1, -1, 3, true), (-2, 0, 2, false), (1, 0, 2, false)];

    private static readonly (sbyte Column, sbyte Row, sbyte Length, bool Lit)[] s_closed =
        [(-2, -3, 1, true), (2, -3, 1, true), (-2, -2, 2, true), (1, -2, 2, true), (-1, -1, 1, false), (1, -1, 1, false)];

    private readonly WildSpots _spots = new(Max);
    private readonly StartleMemory _startle = new();

    /// <summary>Gets whether butterflies live in a biome.</summary>
    public static bool LivesIn(BiomeKind biome) =>
        biome is BiomeKind.LushPlains or BiomeKind.BlossomWoods or BiomeKind.TropicalJungle;

    /// <summary>Gets where a butterfly of <paramref name="home"/> flits at <paramref name="time"/>.</summary>
    public static Vector2 Wander(Vector2 home, uint seed, float time)
    {
        float phase = AmbientAnimator.Hash01(seed, 31) * MathF.Tau;
        return home + new Vector2(
            (MathF.Sin((time * 0.7f) + phase) * 18f) + (MathF.Sin((time * 2.3f) + phase) * 4f),
            (MathF.Cos((time * 0.9f) + phase) * 11f) + (MathF.Sin((time * 3.1f) + phase) * 3f));
    }

    /// <summary>Finds the butterflies whose places are around the view.</summary>
    public void Survey(ChunkWorld2D world, float tileSize, Vector2 min, Vector2 max)
    {
        _spots.Begin((min + max) * 0.5f);
        for (int cy = (int)MathF.Floor(min.Y / Cell); cy <= (int)MathF.Floor(max.Y / Cell); cy++)
        {
            for (int cx = (int)MathF.Floor(min.X / Cell); cx <= (int)MathF.Floor(max.X / Cell); cx++)
            {
                uint seed = WildGrid.Seed(cx, cy, 0x425554u);
                if (AmbientAnimator.Hash01(seed, 30) >= 0.6f)
                {
                    continue;
                }

                Vector2 home = WildGrid.Point(cx, cy, Cell, seed);
                if (LivesIn(WildGrid.BiomeAt(world, tileSize, home)))
                {
                    _spots.Offer(home, seed);
                }
            }
        }
    }

    /// <summary>Forgets every butterfly.</summary>
    public void Clear() => _spots.Clear();

    /// <summary>Draws the butterflies; with <paramref name="still"/> they hold their wings open and do not dart off.</summary>
    public void Draw(GeometryBatch batch, float time, Vector2 player, float activity, bool still)
    {
        if (activity <= 0.3f)
        {
            return;
        }

        float pixel = WildPixels.Of(batch);
        byte alpha = (byte)(255f * activity);
        ColorRgba ink = new(20, 24, 36, alpha);
        ColorRgba shadow = new(18, 22, 40, (byte)(50f * activity));
        foreach (WildSpot spot in _spots.Spots)
        {
            Vector2 at = Wander(spot.Position, spot.Seed, time);
            if (!still)
            {
                at += _startle.Offset(spot.Seed, at, player, time, 40f, 24f, 0.5f);
            }

            bool open = still || ((int)((time / BeatSeconds) + (spot.Seed % 7u)) & 1) == 0;
            ColorRgba wing = s_wings[spot.Seed % (uint)s_wings.Length];
            WildPixels.Box(batch, at + new Vector2(0f, 14f), 6f, 2f, shadow, pixel);
            DrawBody(batch, at, open ? s_open : s_closed, new ColorRgba(wing.R, wing.G, wing.B, alpha), ink, pixel);
        }
    }

    private static void DrawBody(
        GeometryBatch batch, Vector2 at, (sbyte Column, sbyte Row, sbyte Length, bool Lit)[] wings, ColorRgba color, ColorRgba ink, float pixel)
    {
        Vector2 origin = WildPixels.Snap(at, pixel);
        ColorRgba dark = new((byte)(color.R * 0.68f), (byte)(color.G * 0.68f), (byte)(color.B * 0.68f), color.A);
        foreach ((sbyte column, sbyte row, sbyte length, bool lit) in wings)
        {
            WildPixels.Block(batch, origin, column, row, length, 1, lit ? color : dark, pixel);
        }

        WildPixels.Block(batch, origin, 0, -2, 1, 3, ink, pixel);
    }
}
