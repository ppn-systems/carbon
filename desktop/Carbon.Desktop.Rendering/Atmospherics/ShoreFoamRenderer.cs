// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// Foam on the water along the coast: runs of small squares with unequal gaps that run up to the shore and dissolve,
/// one wave travelling along it. On the Low preset they lie still.
/// </summary>
internal static class ShoreFoamRenderer
{
    /// <summary>The most foam squares one tile gets.</summary>
    public const int SquaresPerTile = 4;

    // A shore segment is laid out in this many cells, one square wide each.
    private const int Cells = 16;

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

    /// <summary>
    /// Lays the squares of one segment out in runs of one to three with unequal gaps; about one run in three lies one
    /// cell further out. Gets for each square its cell (0..15), its run and whether it is further out.
    /// </summary>
    public static void Layout(uint seed, Span<(int Cell, int Run, bool Out)> squares)
    {
        int cell = (int)(AmbientAnimator.Hash01(seed, 101) * 2f);
        int gap = (int)(AmbientAnimator.Hash01(seed, 102) * 3f);
        for (int i = 0, run = 0; i < squares.Length; run++)
        {
            int length = 1 + (int)(AmbientAnimator.Hash01(seed, 103 + (run * 3)) * 3f);
            bool further = AmbientAnimator.Hash01(seed, 104 + (run * 3)) < 1f / 3f;
            for (int k = 0; k < length && i < squares.Length; k++)
            {
                squares[i++] = (cell++, run, further);
            }

            // Gaps of 2, 3 and 4 cells in turn, so neighbouring gaps are never equal.
            cell += 2 + ((gap + run) % 3);
        }
    }

    /// <summary>Draws the foam of one shore segment.</summary>
    public static void Draw(GeometryBatch batch, in ChunkTerrainRenderer.RippleSpot spot, float time, float tileSize, bool still)
    {
        float unit = tileSize / 32f;
        float pixel = batch.MinLineThickness;
        bool stopped = still || ReduceMotion;
        int count = stopped ? Math.Min(2, spot.ShoreSquares) : spot.ShoreSquares;
        Span<(int Cell, int Run, bool Out)> squares = stackalloc (int, int, bool)[SquaresPerTile];
        squares = squares[..count];
        Layout((uint)spot.Seed, squares);
        int run = -1;
        (float Run, float Alpha) wave = (1f, 0.7f);
        foreach ((int cell, int inRun, bool further) in squares)
        {
            Vector2 point = Vector2.Lerp(spot.ShoreA, spot.ShoreB, (cell + 0.5f) / Cells);
            if (!stopped && inRun != run)
            {
                // A run moves as one: it takes the wave of its first square.
                run = inRun;
                wave = Wave(Phase(time, point, tileSize));
            }

            if (wave.Alpha <= 0.02f)
            {
                continue;
            }

            // It ends on the pale edge, where the water reaches into the land.
            float side = SquareUnits * unit;
            float reach = ShorelineBaker.PaleCentre(spot.ShoreA, spot.ShoreB, point, spot.ToShore, unit);
            float offset = ((reach - (RunUnits * (1f - wave.Run))) * unit) - (further ? side : 0f);
            Vector2 at = point + (spot.ToShore * offset);
            float left = at.X - (side * 0.5f);
            float top = at.Y - (side * 0.5f);
            if (pixel > 0f)
            {
                left = MathF.Round(left / pixel) * pixel;
                top = MathF.Round(top / pixel) * pixel;
            }

            batch.FillRectangle(new RectangleF(left, top, side, side), s_foam.WithAlpha((byte)(235f * wave.Alpha)));
        }
    }
}
