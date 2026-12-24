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
        ColorRgba outline = new(15, 23, 42);
        ColorRgba stem = new(170, 196, 160);
        ColorRgba leaf = new(58, 112, 80);
        foreach (WildSpot spot in _spots.Spots)
        {
            ColorRgba cap = WildGrid.BiomeAt(world, tileSize, spot.Position) == BiomeKind.MistySwamp ? s_swamp : s_forest;
            ColorRgba tip = new((byte)((cap.R + 255) / 2), (byte)((cap.G + 255) / 2), (byte)((cap.B + 255) / 2));
            Vector2 foot = new(MathF.Round(spot.Position.X / pixel) * pixel, MathF.Round(spot.Position.Y / pixel) * pixel);

            // A tuft of leaves, a tall domed cap and a smaller one beside it.
            Run(batch, foot, -3, 0, 7, leaf, pixel);
            Run(batch, foot, -4, -1, 1, leaf, pixel);
            Run(batch, foot, 4, -1, 1, leaf, pixel);
            Run(batch, foot, -2, -5, 5, outline, pixel);
            Run(batch, foot, 0, -3, 1, stem, pixel);
            Run(batch, foot, 0, -2, 1, stem, pixel);
            Run(batch, foot, 0, -1, 1, stem, pixel);
            Run(batch, foot, -2, -4, 5, cap, pixel);
            Run(batch, foot, -1, -5, 3, cap, pixel);
            Run(batch, foot, -1, -5, 1, tip, pixel);
            Run(batch, foot, -1, -6, 3, outline, pixel);
            Run(batch, foot, 3, -1, 1, stem, pixel);
            Run(batch, foot, 2, -2, 3, cap, pixel);
            Run(batch, foot, 3, -3, 1, tip, pixel);
            lights.Add(new PointLight(spot.Position + new Vector2(0f, -4f), 30f, cap, Intensity(spot.Seed, time, steady)));
        }
    }

    // A row of art pixels, counted from the plant's foot.
    private static void Run(GeometryBatch batch, Vector2 foot, int column, int row, int length, ColorRgba color, float pixel) =>
        batch.FillRectangle(new RectangleF(foot.X + (column * pixel), foot.Y + (row * pixel), length * pixel, pixel), color);
}
