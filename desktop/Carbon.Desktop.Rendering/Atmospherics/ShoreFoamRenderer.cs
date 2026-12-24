// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>Foam on the water along the coast.</summary>
internal static class ShoreFoamRenderer
{
    /// <summary>
    /// Gets the lapping wave on a shoreline tile at <paramref name="time"/>: how far the crest has rolled toward the
    /// shore (0 = tile centre, 1 = the waterline) and how bright the foam is. A wave rolls in over the first 60 % of
    /// its cycle, then its wash fades at the waterline; neighbouring tiles are out of step.
    /// </summary>
    /// <param name="seed">The tile's seed.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <returns>The crest position and the foam alpha, 0..1.</returns>
    public static (float Crest, float Alpha) ShoreWave(uint seed, float time)
    {
        float period = 3.2f + (AmbientAnimator.Hash01(seed, 5) * 1.2f);
        float phase = AmbientAnimator.Frac((time / period) + AmbientAnimator.Hash01(seed, 6));
        if (phase < 0.6f)
        {
            float t = phase / 0.6f;
            float crest = 1f - ((1f - t) * (1f - t)); // eases in as it reaches the shore
            return (crest, 0.35f + (0.65f * t));
        }

        return (1f, 1f - ((phase - 0.6f) / 0.4f));
    }

    // A foam crest rolling in along the tile toward the shore, then a fading wash line at the waterline.
    /// <summary>Draws the foam of one shoreline tile.</summary>
    public static void Draw(GeometryBatch batch, in ChunkTerrainRenderer.RippleSpot spot, float time, float tileSize)
    {
        uint seed = (uint)spot.Seed;
        (float crest, float alpha) = ShoreWave(seed, time);
        Vector2 across = new(-spot.ToShore.Y, spot.ToShore.X);
        float half = tileSize * 0.30f;
        Vector2 line = spot.Centre + (spot.ToShore * (crest * tileSize * 0.38f));
        float wobble = MathF.Sin((time * 2.1f) + AmbientAnimator.Hash01(seed, 7)) * 0.9f;
        Vector2 a = line - (across * half) + (spot.ToShore * wobble);
        Vector2 b = line + (across * half) - (spot.ToShore * wobble);
        batch.DrawLine(a, b, new ColorRgba(240, 252, 255, (byte)(115f * alpha)), 1.5f);

        // Bubbly trail a little behind the crest.
        Vector2 trail = line - (spot.ToShore * 3.5f);
        batch.DrawLine(trail - (across * half * 0.65f), trail + (across * half * 0.55f), new ColorRgba(220, 244, 250, (byte)(56f * alpha)), 1.0f);
    }
}
