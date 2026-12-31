// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Fishing.Painters;

/// <summary>
/// The line: one art pixel wide, on the grid, one quad for every straight run of cells, so that a line at full reach
/// stays cheap. A snapped line's loose end curls back from the tip.
/// </summary>
internal static class FishingLinePainter
{
    private const int CurlSteps = 16;
    private const float CurlStep = 2.2f;
    private static readonly ColorRgba s_line = new(236, 240, 245, 190);

    /// <summary>Draws the line <paramref name="pose"/> describes, from <paramref name="tip"/>.</summary>
    public static void Draw(GeometryBatch batch, Vector2 tip, in LinePose pose)
    {
        if (!pose.Shown)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);
        Vector2 across = pose.End - tip;
        across = across.LengthSquared() > 1f ? Vector2.Normalize(new Vector2(-across.Y, across.X)) : Vector2.UnitY;
        Vector2 bend = Vector2.Lerp(tip, pose.End, 0.55f) + new Vector2(0f, pose.Sag * 2f) + (across * pose.Tremble * 2f) + pose.Bow;
        // The curve runs fastest along its longer leg, at twice that leg per unit of t; a step must not pass a cell.
        int steps = Math.Max(1, (int)MathF.Ceiling(2f * MathF.Max(Vector2.Distance(tip, bend), Vector2.Distance(bend, pose.End)) / px));
        CellRun run = default;
        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            Vector2 at = Vector2.Lerp(Vector2.Lerp(tip, bend, t), Vector2.Lerp(bend, pose.End, t), t);
            run.Add(batch, px, at, s_line);
        }

        run.Flush(batch, px, s_line);
    }

    /// <summary>Draws the loose end of a snapped line, curling back from <paramref name="tip"/> as <paramref name="curl"/> goes to 1.</summary>
    public static void DrawLoose(GeometryBatch batch, Vector2 tip, float curl, float side)
    {
        float px = PixelGround.Pixel(batch);
        float length = 1f - (0.45f * curl);
        Vector2 at = tip;
        CellRun run = default;
        for (int i = 0; i < CurlSteps; i++)
        {
            float t = (float)i / CurlSteps;
            // Out toward where it pulled, down, and round back on itself.
            float angle = (MathF.PI * 0.5f) - (side * MathF.PI * 0.35f * (1f - curl)) + (side * t * t * MathF.PI * 2.2f * curl);
            (float sin, float cos) = MathF.SinCos(angle);
            at += new Vector2(cos, sin) * CurlStep * length;
            run.Add(batch, px, at, s_line);
        }

        run.Flush(batch, px, s_line);
    }
}
