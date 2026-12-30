// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics.Weather;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>
/// Night fireflies (crimson embers under a blood moon): small blinking squares in groups of three to five that hang
/// about bushes and water, each dragging a short tail. Everything is a function of the clock and the place.
/// </summary>
internal sealed class FireflyField
{
    private const int Groups = 6;
    private const int MostPerGroup = 5;

    /// <summary>The most fireflies abroad at once.</summary>
    public const int MaxFlies = Groups * MostPerGroup;

    /// <summary>How long a firefly stays lit.</summary>
    public const float OnSeconds = 0.3f;

    private const float HaloRadius = 4.8f; // 60 % of the old halo, so they stop looking like green lamps
    private const float LightRadius = 20f;
    private static readonly ColorRgba s_body = new(244, 255, 176);
    private static readonly ColorRgba s_blood = new(244, 72, 72);
    private static readonly byte[] s_tail = [80, 50, 20];

    private readonly WildSpots _groups = new(Groups);

    /// <summary>Gets how many groups have a home in view.</summary>
    public int GroupCount => _groups.Count;

    /// <summary>Forgets the homes before the ground in view offers them again.</summary>
    public void Begin(Vector2 centre) => _groups.Begin(centre);

    /// <summary>Forgets every home.</summary>
    public void Clear() => _groups.Clear();

    /// <summary>Offers a bush or a patch of water as a group's home.</summary>
    public void Offer(Vector2 position, uint seed) => _groups.Offer(position, seed);

    /// <summary>Gets how much the hour and weather let fireflies out: 0 by day and in heavy rain, 1 deep in the night.</summary>
    public static float Fade(float night, float rain) =>
        night > 0.4f && rain < 0.5f ? (night - 0.4f) / 0.6f * (1f - (rain * 2f)) : 0f;

    /// <summary>Gets how far through its flash a firefly is (0..1), or -1 while it is dark: 0.9 to 2 s dark between flashes.</summary>
    public static float Flash(uint seed, float time)
    {
        float period = OnSeconds + 0.9f + (1.1f * AmbientAnimator.Hash01(seed, 11));
        float age = AmbientAnimator.Frac((time / period) + AmbientAnimator.Hash01(seed, 12)) * period;
        return age < OnSeconds ? age / OnSeconds : -1f;
    }

    /// <summary>
    /// Gets the flash that is shown. With reduced flashes nothing blinks: one firefly in four, chosen by its own seed, stays
    /// lit, about as many as are alight at once when they flash.
    /// </summary>
    public static float Shown(uint seed, float time, bool steady)
    {
        if (!steady)
        {
            return Flash(seed, time);
        }

        return AmbientAnimator.Hash01(seed, 17) < 0.25f ? 0f : -1f;
    }

    /// <summary>Gets where a firefly of the group at <paramref name="home"/> is.</summary>
    public static Vector2 Position(Vector2 home, uint seed, float time)
    {
        float t = time * (0.5f + (0.5f * AmbientAnimator.Hash01(seed, 13)));
        float phase = AmbientAnimator.Hash01(seed, 14) * MathF.Tau;
        Vector2 perch = new((AmbientAnimator.Hash01(seed, 15) - 0.5f) * 44f, (AmbientAnimator.Hash01(seed, 16) - 0.7f) * 30f);
        return home + perch + new Vector2(MathF.Sin(t + phase) * 16f, MathF.Cos((t * 1.4f) + phase) * 10f);
    }

    /// <summary>Draws the lit fireflies; <paramref name="rich"/> adds the halo, the peak's cross and the tail.</summary>
    public void Draw(GeometryBatch batch, float time, float fade, float blood, bool rich, bool steady)
    {
        float pixel = WildPixels.Of(batch);
        ColorRgba body = Tint(blood);
        Span<WildSpot> flies = stackalloc WildSpot[MaxFlies];
        foreach (WildSpot fly in flies[..this.ListFlies(flies)])
        {
            float flash = Shown(fly.Seed, time, steady);
            if (flash < 0f)
            {
                continue;
            }

            Vector2 at = Position(fly.Position, fly.Seed, time);
            byte alpha = (byte)(255f * fade);
            if (rich)
            {
                for (int k = s_tail.Length - 1; k >= 0; k--)
                {
                    Vector2 past = Position(fly.Position, fly.Seed, time - (0.22f * (k + 1)));
                    WildPixels.Box(batch, past, 2f, 2f, new ColorRgba(body.R, body.G, body.B, (byte)(s_tail[k] * fade)), pixel);
                }

                ColorRgba halo = new(body.R, body.G, body.B, (byte)(38f * fade));
                WildPixels.Box(batch, at, HaloRadius * 2f, HaloRadius, halo, pixel);
                WildPixels.Box(batch, at, HaloRadius, HaloRadius * 2f, halo, pixel);
                if (flash is > 0.3f and < 0.7f)
                {
                    ColorRgba arm = new(body.R, body.G, body.B, (byte)(170f * fade));
                    WildPixels.Box(batch, at, 3f * pixel, pixel, arm, pixel);
                    WildPixels.Box(batch, at, pixel, 3f * pixel, arm, pixel);
                }
            }

            WildPixels.Box(batch, at, 2f, 2f, new ColorRgba(body.R, body.G, body.B, alpha), pixel);
        }
    }

    /// <summary>Adds the lit fireflies as small lights, at the places <see cref="Draw"/> puts them.</summary>
    public void CollectLights(List<PointLight> lights, float time, float fade, float blood, bool steady)
    {
        ColorRgba color = Tint(blood);
        Span<WildSpot> flies = stackalloc WildSpot[MaxFlies];
        foreach (WildSpot fly in flies[..this.ListFlies(flies)])
        {
            if (Shown(fly.Seed, time, steady) >= 0f)
            {
                lights.Add(new PointLight(Position(fly.Position, fly.Seed, time), LightRadius, color, 0.55f * fade));
            }
        }
    }

    // Every fly there is, each with its group's home and its own seed: three to five to a group.
    private int ListFlies(Span<WildSpot> flies)
    {
        int count = 0;
        foreach (WildSpot group in _groups.Spots)
        {
            int size = 3 + (int)(group.Seed % 3u);
            for (int i = 0; i < size; i++)
            {
                flies[count++] = new WildSpot(group.Position, group.Seed + (uint)(i * 7919));
            }
        }

        return count;
    }

    private static ColorRgba Tint(float blood) =>
        new(
            (byte)Math.Clamp(s_body.R + ((s_blood.R - s_body.R) * blood), 0f, 255f),
            (byte)Math.Clamp(s_body.G + ((s_blood.G - s_body.G) * blood), 0f, 255f),
            (byte)Math.Clamp(s_body.B + ((s_blood.B - s_body.B) * blood), 0f, 255f),
            255);
}
