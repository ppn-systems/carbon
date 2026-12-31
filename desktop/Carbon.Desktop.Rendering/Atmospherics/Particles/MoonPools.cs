// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics.Weather;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>
/// Pools of moonlight: soft cool lights standing on a hashed grid of the world and drifting slowly, so a night has
/// shape. Only the pools are lighter; the darkness around them is ADR-068's. A pool is light in a clearing: none lies
/// on water, in the deep shade of trees or in a cave.
/// </summary>
internal sealed class MoonPools
{
    /// <summary>The most pools lit at once.</summary>
    public const int Max = 10;

    /// <summary>The side of a grid cell; at most one pool stands in each.</summary>
    public const float Cell = 320f;

    private const float DriftUnits = 24f;
    private const float DriftSeconds = 14f;
    private const float PeakIntensity = 0.3f;
    private static readonly ColorRgba s_moon = new(127, 156, 224);

    // How far from its place a pool's light can fall: the largest radius and the drift.
    private const float PoolHalfWidth = 150f + DriftUnits;

    // This many crowns about a place make its shade deep.
    private const int DeepShadeTrees = 2;
    private const float ShadeSpan = 80f;

    private readonly WildSpots _spots = new(Max);

    /// <summary>Gets how much moonlight reaches the ground, 0 to 1: the moon's own, less what the rain takes.</summary>
    public static float Moonlight(float moonLight, float rain) =>
        Math.Clamp(moonLight, 0f, 1f) * (1f - Math.Clamp(rain, 0f, 1f));

    /// <summary>Gets how strong a pool is: 0.3 of <see cref="Moonlight"/>, so none at new moon.</summary>
    public static float Intensity(float moonLight, float rain) => PeakIntensity * Moonlight(moonLight, rain);

    /// <summary>Gets a pool's radius, 90 to 150.</summary>
    public static float Radius(uint seed) => 90f + (60f * AmbientAnimator.Hash01(seed, 21));

    /// <summary>Gets where the pool of a cell is at <paramref name="time"/>.</summary>
    public static Vector2 Position(Vector2 home, uint seed, float time)
    {
        float wave = ((time / DriftSeconds) + AmbientAnimator.Hash01(seed, 22)) * MathF.Tau;
        return home + new Vector2(MathF.Sin(wave) * DriftUnits, MathF.Cos(wave) * DriftUnits * 0.4f);
    }

    /// <summary>Forgets every pool.</summary>
    public void Clear() => _spots.Clear();

    /// <summary>Adds the pools around the view to the frame's lights.</summary>
    /// <param name="lights">The frame's lights.</param>
    /// <param name="time">Clock the pools drift by; a still clock holds them.</param>
    /// <param name="min">View top-left.</param>
    /// <param name="max">View bottom-right.</param>
    /// <param name="intensity">From <see cref="Intensity"/>.</param>
    /// <param name="world">The ground the pools ask.</param>
    public void Collect(List<PointLight> lights, float time, Vector2 min, Vector2 max, float intensity, ChunkWorld2D world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (intensity <= 0f)
        {
            return;
        }

        _spots.Begin((min + max) * 0.5f);
        Vector2 from = min - new Vector2(PoolHalfWidth);
        Vector2 to = max + new Vector2(PoolHalfWidth);
        for (int cy = (int)MathF.Floor(from.Y / Cell); cy <= (int)MathF.Floor(to.Y / Cell); cy++)
        {
            for (int cx = (int)MathF.Floor(from.X / Cell); cx <= (int)MathF.Floor(to.X / Cell); cx++)
            {
                uint seed = WildGrid.Seed(cx, cy, 0x4D4F4Fu);
                if (AmbientAnimator.Hash01(seed, 20) >= 0.8f)
                {
                    continue;
                }

                // Only a pool whose light can touch the view.
                Vector2 home = WildGrid.Point(cx, cy, Cell, seed);
                if (Vector2.Distance(home, Vector2.Clamp(home, min, max)) <= Radius(seed) + DriftUnits && Takes(world, home, Radius(seed)))
                {
                    _spots.Offer(home, seed);
                }
            }
        }

        foreach (WildSpot spot in _spots.Spots)
        {
            lights.Add(new PointLight(Position(spot.Position, spot.Seed, time), Radius(spot.Seed), s_moon, intensity));
        }
    }

    /// <summary>Gets whether the ground at a place takes a pool of this radius.</summary>
    public static bool Takes(ChunkWorld2D world, Vector2 home, float radius)
    {
        ArgumentNullException.ThrowIfNull(world);
        float half = radius * 0.5f;
        return WildGrid.BiomeAt(world, world.TileSize, home) != BiomeKind.Cavern &&
            IsDry(world, home) &&
            IsDry(world, home + new Vector2(half, 0f)) &&
            IsDry(world, home - new Vector2(half, 0f)) &&
            IsDry(world, home + new Vector2(0f, half)) &&
            IsDry(world, home - new Vector2(0f, half)) &&
            !IsDeepShade(world, home);
    }

    private static bool IsDry(ChunkWorld2D world, Vector2 at) => world.Water.GetWaterDepthAt(at) <= 0f;

    private static bool IsDeepShade(ChunkWorld2D world, Vector2 at)
    {
        int crowns = 0;
        foreach (Chunk2D chunk in world.Chunks.Active)
        {
            chunk.GetBounds(world.TileSize, out float minX, out float minY, out float maxX, out float maxY);
            if (at.X < minX - ShadeSpan || at.X > maxX + ShadeSpan || at.Y < minY - ShadeSpan || at.Y > maxY + ShadeSpan)
            {
                continue;
            }

            for (int i = 0; i < chunk.Props.Count && crowns < DeepShadeTrees; i++)
            {
                MapProp tree = chunk.Props[i];
                if (tree.HasCanopy && !tree.Destructibility.IsDestroyed && Vector2.DistanceSquared(tree.WorldPosition, at) < ShadeSpan * ShadeSpan)
                {
                    crowns++;
                }
            }
        }

        return crowns >= DeepShadeTrees;
    }
}
