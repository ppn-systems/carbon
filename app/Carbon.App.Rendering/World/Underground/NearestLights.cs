// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.App.Rendering.Common.LightingAndWeather;

namespace Carbon.App.Rendering.World.Underground;

/// <summary>
/// Keeps the lights of a frame to a number, the nearest first. The ones near the cut fade with their distance from it, so
/// that a light dims away as the hero walks on and none appears or goes at once. Allocation-free.
/// </summary>
internal static class NearestLights
{
    // The most lights ranked in one frame; any past it are dropped unranked.
    private const int MostRanked = 256;

    /// <summary>Keeps at most <paramref name="most"/> lights.</summary>
    /// <param name="lights">The lights of the frame.</param>
    /// <param name="centre">What the lights are ranked by their distance from.</param>
    /// <param name="most">How many stay.</param>
    /// <param name="band">Over how many world units before the first dropped light the others fade.</param>
    public static void Keep(List<PointLight> lights, Vector2 centre, int most, float band)
    {
        ArgumentNullException.ThrowIfNull(lights);
        ArgumentOutOfRangeException.ThrowIfNegative(most);
        if (lights.Count <= most)
        {
            return;
        }

        Span<float> ranked = stackalloc float[MostRanked];
        Span<PointLight> span = CollectionsMarshal.AsSpan(lights);
        int count = Math.Min(span.Length, MostRanked);
        for (int i = 0; i < count; i++)
        {
            ranked[i] = Vector2.Distance(span[i].Position, centre);
        }

        ranked[..count].Sort();

        // The distance of the nearest light that does not stay.
        float cut = ranked[most];
        int kept = 0;
        for (int i = 0; i < count && kept < most; i++)
        {
            float share = Math.Clamp((cut - Vector2.Distance(span[i].Position, centre)) / band, 0f, 1f);
            if (share > 0f)
            {
                span[kept++] = span[i] with { Intensity = span[i].Intensity * share };
            }
        }

        lights.RemoveRange(kept, lights.Count - kept);
    }
}
