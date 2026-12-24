// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// Foam on the water along the coast: small squares that run up to the shore and dissolve, one wave travelling along
/// it. Without a pixel grid (the Low preset) they lie still.
/// </summary>
internal static class ShoreFoamRenderer
{
    private const float RunSeconds = 1.9f;
    private const float FadeSeconds = 1.3f;
    private const float RunUnits = 6f;
    private const float SquareUnits = 2f;
    private const float WaveTiles = 7f;

    private static readonly ColorRgba s_foam = new(0xEA, 0xF8, 0xFF, 255);

    // Prompt 138 brings the setting; until then motion is never reduced.
    private static bool ReduceMotion => false;

    /// <summary>
    /// Gets the wave at a moment of its cycle: how much of its run toward the shore is done (0..1, easing out) and how
    /// bright the foam is. It fades in while it starts, then dissolves at the waterline.
    /// </summary>
    /// <param name="phase">Position in the cycle, 0..1.</param>
    public static (float Run, float Alpha) Wave(float phase)
    {
        float seconds = phase * (RunSeconds + FadeSeconds);
        if (seconds < RunSeconds)
        {
            float t = seconds / RunSeconds;
            return (1f - ((1f - t) * (1f - t)), MathF.Min(1f, t * 3f));
        }

        return (1f, Math.Clamp(1f - ((seconds - RunSeconds) / FadeSeconds), 0f, 1f));
    }

    /// <summary>Gets where in its cycle the wave at a point of the coast is; it moves with x + y, so one wave runs along.</summary>
    public static float Phase(float time, Vector2 position, float tileSize) =>
        AmbientAnimator.Frac((time / (RunSeconds + FadeSeconds)) - ((position.X + position.Y) / (tileSize * WaveTiles)));

    /// <summary>Draws the foam of one shore segment.</summary>
    public static void Draw(GeometryBatch batch, in ChunkTerrainRenderer.RippleSpot spot, float time, float tileSize)
    {
        float unit = tileSize / 32f;
        float pixel = batch.MinLineThickness;
        bool still = pixel <= 0f;
        uint seed = (uint)spot.Seed;
        int count = still ? Math.Min(2, spot.ShoreSquares) : spot.ShoreSquares;
        for (int i = 0; i < count; i++)
        {
            float t = (i + 0.2f + (0.6f * AmbientAnimator.Hash01(seed, i))) / count;
            Vector2 point = Vector2.Lerp(spot.ShoreA, spot.ShoreB, t);
            (float run, float alpha) = still ? (1f, 0.7f) : Wave(Phase(time, point, tileSize));
            if (alpha <= 0.02f)
            {
                continue;
            }

            if (ReduceMotion)
            {
                run = 1f;
            }

            // It ends on the pale edge, where the water reaches into the land.
            float reach = ShorelineBaker.StepAt(spot.ShoreA, spot.ShoreB, point, unit) - (spot.ToShore.Y < -0.1f ? 3f : 1f);
            Vector2 at = point + (spot.ToShore * ((reach - (RunUnits * (1f - run))) * unit));
            float side = SquareUnits * unit;
            float left = at.X - (side * 0.5f);
            float top = at.Y - (side * 0.5f);
            if (!still)
            {
                left = MathF.Round(left / pixel) * pixel;
                top = MathF.Round(top / pixel) * pixel;
            }

            batch.FillRectangle(new RectangleF(left, top, side, side), s_foam.WithAlpha((byte)(235f * alpha)));
        }
    }
}
