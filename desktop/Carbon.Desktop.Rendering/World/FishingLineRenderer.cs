// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// The local player's line and float (ADR-083). While waiting the float bobs; a bite pulls it under, throws rings and
/// raises a mark above it. Allocation-free.
/// </summary>
internal static class FishingLineRenderer
{
    private static readonly ColorRgba s_line = new(236, 240, 245, 200);
    private static readonly ColorRgba s_floatTop = new(220, 60, 50, 255);
    private static readonly ColorRgba s_floatBottom = new(245, 245, 240, 255);
    private static readonly ColorRgba s_outline = new(20, 24, 32, 255);
    private static readonly ColorRgba s_mark = new(255, 214, 64, 255);
    private static readonly ColorRgba s_ripple = new(225, 242, 255, 170);

    /// <summary>Draws the line from the angler's rod tip to the float.</summary>
    public static void Draw(GeometryBatch batch, in FishingView line, Vector2 playerPos, float tileSize, float time)
    {
        if (!line.IsActive)
        {
            return;
        }

        bool bite = line.Phase == FishingPhase.Bite;
        Vector2 water = new((line.TileX + 0.5f) * tileSize, (line.TileY + 0.5f) * tileSize);
        Vector2 toward = water - playerPos;
        toward = toward.LengthSquared() > 1e-4f ? Vector2.Normalize(toward) : Vector2.UnitX;
        Vector2 tip = playerPos + new Vector2(toward.X * 14f, (toward.Y * 6f) - 16f);
        float bob = bite ? 3f + (MathF.Sin(time * 26f) * 1.5f) : MathF.Sin(time * 2.4f) * 1.2f;
        Vector2 buoy = water + new Vector2(0f, bob);

        // A waiting line hangs; a taken one is pulled tight.
        Vector2 sag = Vector2.Lerp(tip, buoy, 0.5f) + new Vector2(0f, bite ? 0f : 9f);
        batch.DrawLine(tip, sag, s_line, 1f);
        batch.DrawLine(sag, buoy, s_line, 1f);

        float ring = bite ? time * 1.8f % 1f : time * 0.5f % 1f;
        batch.DrawCircle(water, 5f + (ring * (bite ? 16f : 9f)), s_ripple with { A = (byte)(170f * (1f - ring)) }, 20, bite ? 2f : 1f);

        batch.FillCircle(buoy, 5f, s_outline, 14);
        batch.FillCircle(buoy + new Vector2(0f, 1f), 3.6f, s_floatBottom, 14);
        if (!bite)
        {
            batch.FillCircle(buoy + new Vector2(0f, -1.4f), 3.4f, s_floatTop, 14);
            return;
        }

        batch.FillCircle(buoy, 3.6f, s_floatTop, 14);
        Vector2 mark = water + new Vector2(0f, -26f - MathF.Abs(MathF.Sin(time * 8f) * 3f));
        batch.FillRectangle(new(mark.X - 4f, mark.Y - 11f, 8f, 16f), s_outline);
        batch.FillRectangle(new(mark.X - 2f, mark.Y - 9f, 4f, 12f), s_mark);
        batch.FillCircle(mark + new Vector2(0f, 10f), 4f, s_outline, 10);
        batch.FillCircle(mark + new Vector2(0f, 10f), 2.2f, s_mark, 10);
    }
}
