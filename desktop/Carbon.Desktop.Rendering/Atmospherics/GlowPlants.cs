// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// Plants that glow: one mushroom cluster in twelve keeps a shining sprout at its foot, and in the forests a few
/// flowers shine on their own. Teal in the swamp, violet elsewhere; their light breathes.
/// </summary>
internal sealed class GlowPlants
{
    /// <summary>The most glowing plants lit at once.</summary>
    public const int Max = 10;

    /// <summary>Seconds one breath of the light takes.</summary>
    public const float BreathSeconds = 2.4f;

    private const float FlowerCell = 64f;
    private static readonly ColorRgba s_swamp = new(111, 242, 208);
    private static readonly ColorRgba s_forest = new(182, 160, 255);

    private readonly WildSpots _spots = new(Max);

    /// <summary>Gets whether this mushroom or forest flower glows: one in twelve.</summary>
    public static bool Glows(uint seed) => seed % 12u == 0u;

    /// <summary>Gets the light's intensity, breathing about 0.35; steady with reduced flashes.</summary>
    public static float Intensity(uint seed, float time, bool steady) =>
        steady ? 0.35f : 0.35f * (1f + (0.3f * MathF.Sin(((time / BreathSeconds) + AmbientAnimator.Hash01(seed, 81)) * MathF.Tau)));

    /// <summary>Forgets the plants before the ground in view offers them again.</summary>
    public void Begin(Vector2 centre) => _spots.Begin(centre);

    /// <summary>Offers a mushroom cluster; one in twelve glows, beside its cluster.</summary>
    public void OfferMushroom(Vector2 position, float radius)
    {
        uint seed = WildGrid.Seed(position, 0x4D5553u);
        if (Glows(seed))
        {
            _spots.Offer(position + new Vector2(radius * 0.95f, radius * 0.4f), seed);
        }
    }

    /// <summary>Finds the glowing flowers of the forest floor around the view.</summary>
    public void SurveyFlowers(ChunkWorld2D world, float tileSize, Vector2 min, Vector2 max)
    {
        for (int cy = (int)MathF.Floor(min.Y / FlowerCell); cy <= (int)MathF.Floor(max.Y / FlowerCell); cy++)
        {
            for (int cx = (int)MathF.Floor(min.X / FlowerCell); cx <= (int)MathF.Floor(max.X / FlowerCell); cx++)
            {
                uint seed = WildGrid.Seed(cx, cy, 0x464C57u);
                if (!Glows(seed))
                {
                    continue;
                }

                Vector2 at = WildGrid.Point(cx, cy, FlowerCell, seed);
                BiomeKind biome = WildGrid.BiomeAt(world, tileSize, at);
                if (biome is BiomeKind.AncientForest or BiomeKind.MistySwamp)
                {
                    _spots.Offer(at, seed);
                }
            }
        }
    }

    /// <summary>Draws the plants and, when the night is dark enough for them to matter, adds their light.</summary>
    public void Draw(GeometryBatch batch, ChunkWorld2D world, float tileSize, List<PointLight> lights, float time, bool steady)
    {
        float pixel = WildPixels.Of(batch);
        ColorRgba outline = new(15, 23, 42, 230);
        ColorRgba stem = new(206, 214, 220);
        foreach (WildSpot spot in _spots.Spots)
        {
            ColorRgba cap = WildGrid.BiomeAt(world, tileSize, spot.Position) == BiomeKind.MistySwamp ? s_swamp : s_forest;
            ColorRgba tip = new((byte)((cap.R + 255) / 2), (byte)((cap.G + 255) / 2), (byte)((cap.B + 255) / 2));

            // A domed cap with a smaller one beside it, low in the grass.
            Sprout(batch, spot.Position, 4f, 3f, cap, tip, stem, outline, pixel);
            Sprout(batch, spot.Position + new Vector2(3f * pixel, pixel), 2f, 2f, cap, tip, stem, outline, pixel);
            lights.Add(new PointLight(spot.Position + new Vector2(2f, -4f), 30f, cap, Intensity(spot.Seed, time, steady)));
        }
    }

    // A dome on a one-pixel stem: a wide row under a narrow lit crown, outlined like any other figure.
    private static void Sprout(
        GeometryBatch batch, Vector2 foot, float width, float height, ColorRgba cap, ColorRgba tip, ColorRgba stem, ColorRgba outline, float pixel)
    {
        Vector2 brim = foot - new Vector2(0f, height);
        Vector2 crown = brim - new Vector2(0f, pixel);
        WildPixels.Box(batch, brim, width + (3f * pixel), 3f * pixel, outline, pixel);
        WildPixels.Box(batch, crown, width + pixel, 3f * pixel, outline, pixel);
        WildPixels.Box(batch, foot - new Vector2(0f, height * 0.5f), pixel, height, stem, pixel);
        WildPixels.Box(batch, brim, width + pixel, pixel, cap, pixel);
        WildPixels.Box(batch, crown, width - pixel, pixel, tip, pixel);
    }
}
