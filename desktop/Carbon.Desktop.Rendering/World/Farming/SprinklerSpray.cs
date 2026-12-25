// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>
/// The water of a sprinkler (ADR-125): eight jets of three drops, each at a fixed place on an arc from the head to the
/// edge of the ground it waters. Nothing moves; the drops only light up in turn (<see cref="SprayPulse"/>).
/// </summary>
internal static class SprinklerSpray
{
    private const int Jets = 8;
    private const int Cells = 3;

    // How high the middle of an arc stands, in tiles.
    private const float Lift = 0.45f;

    // Where on the way to the edge the first drop hangs; the last one hangs over the edge itself.
    private const float First = 0.34f;
    private const float Step = (1f - First) / (Cells - 1);

    private static readonly ColorRgba s_water = new(191, 212, 230, 255);

    /// <summary>
    /// Draws the spray of a head over ground of <paramref name="radius"/> tiles around its own; a still spray, as on Low,
    /// shows every drop steady.
    /// </summary>
    public static void Draw(GeometryBatch batch, Vector2 head, int radius, float tile, float time, bool still)
    {
        float pixel = WildPixels.Of(batch);
        float reach = (radius + 0.4f) * tile;
        for (int jet = 0; jet < Jets; jet++)
        {
            (float sin, float cos) = MathF.SinCos((jet * MathF.Tau / Jets) + (MathF.Tau / (Jets * 2)));
            for (int cell = 0; cell < Cells; cell++)
            {
                float along = First + (cell * Step);
                float height = 4f * along * (1f - along) * tile * Lift;
                Vector2 at = WildPixels.Snap(head + new Vector2(cos * reach * along, (sin * reach * along) - height), pixel);

                // The water comes down where the arc ends, in a smaller drop.
                int size = cell == Cells - 1 ? 1 : 2;
                WildPixels.Block(batch, at, 0, 0, size, size, s_water with { A = SprayPulse.AlphaOf(time, jet, cell, Cells, still) }, pixel);
            }
        }
    }
}
