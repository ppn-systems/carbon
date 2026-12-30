// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>The sign of a live waystone: a ring of twelve cells that grows out of it and fades. Allocation-free.</summary>
internal static class WaystoneEffectRenderer
{
    /// <summary>How long one ring takes to grow.</summary>
    public const float RingSeconds = 2.4f;

    private const int Cells = 12;
    private const float SmallRadius = 8f;
    private const float LargeRadius = 22f;

    // The ground is seen from above and a little from the south, so a ring on it is flattened.
    private const float Flatten = 0.6f;

    private static readonly ColorRgba s_ring = new(0x6F, 0xC8, 0xFF);

    /// <summary>Draws the ring of one waystone.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="centre">The middle of the ring.</param>
    /// <param name="cell">The edge of one cell.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="seed">What keeps two waystones from pulsing together.</param>
    /// <param name="still">Show the first picture.</param>
    public static void DrawRing(GeometryBatch batch, Vector2 centre, float cell, float time, float seed, bool still)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float age = still ? 0f : AmbientAnimator.Frac((time / RingSeconds) + seed);
        float radius = SmallRadius + ((LargeRadius - SmallRadius) * age);
        ColorRgba color = s_ring.WithAlphaFactor(still ? 0.85f : 1f - (age * age));
        for (int i = 0; i < Cells; i++)
        {
            (float sin, float cos) = MathF.SinCos(i * (MathF.Tau / Cells));
            Vector2 at = WildPixels.Snap(centre + new Vector2(cos * radius, sin * radius * Flatten) - new Vector2(cell * 0.5f), cell);
            batch.FillRectangle(new RectangleF(at.X, at.Y, cell, cell), color);
        }
    }
}
