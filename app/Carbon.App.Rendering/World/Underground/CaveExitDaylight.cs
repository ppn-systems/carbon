// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.World.Underground;

/// <summary>
/// The way out of a cave: a beam of the daylight outside falling on the ladder, dust turning in it, and its light reaching
/// far. Nothing else under the ground is that pale. Allocation-free.
/// </summary>
internal static class CaveExitDaylight
{
    /// <summary>How far its light reaches, in world units.</summary>
    public const float LightSpan = 240f;

    private const int Motes = 12;
    private const float Cell = 1.5f;
    private const float BeamTop = -40f;
    private const float BeamFoot = 27f;
    private const float Step = 3f;

    /// <summary>Draws the beam on every exit in view and adds its light.</summary>
    public static void Draw(
        GeometryBatch batch, List<PointLight> lights, ReadOnlySpan<(int Tx, int Ty)> exits, float tileSize, in ViewBounds view,
        float hour, float time, bool reduceMotion, bool collectLights)
    {
        Shine(
            batch, lights, exits, tileSize, in view, OutsideDaylight.ColorAt(hour), OutsideDaylight.StrengthAt(hour), time,
            reduceMotion, collectLights);
    }

    /// <summary>Draws a beam of <paramref name="color"/> from above on every way in view and adds its light.</summary>
    public static void Shine(
        GeometryBatch batch, List<PointLight> lights, ReadOnlySpan<(int Tx, int Ty)> ways, float tileSize, in ViewBounds view,
        ColorRgba color, float strength, float time, bool reduceMotion, bool collectLights)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(lights);
        ViewBounds near = view.Grown(LightSpan);
        for (int i = 0; i < ways.Length; i++)
        {
            (int tx, int ty) = ways[i];
            Vector2 corner = new(tx * tileSize, ty * tileSize);
            Vector2 foot = corner + new Vector2(tileSize * 0.5f, BeamFoot);
            if (!near.Holds(foot))
            {
                continue;
            }

            Beam(batch, foot, color);
            Dust(batch, foot, color, reduceMotion ? 0f : time, i);
            if (collectLights)
            {
                lights.Add(new PointLight(foot - new Vector2(0f, 14f), LightSpan, color, strength));
            }
        }
    }

    // Stepped rows that widen towards the floor, and the pool they make on it.
    private static void Beam(GeometryBatch batch, Vector2 foot, ColorRgba color)
    {
        ColorRgba shaft = color with { A = 0x26 };
        ColorRgba core = color with { A = 0x1E };
        for (float y = BeamTop; y < BeamFoot; y += Step)
        {
            float share = (y - BeamTop) / (BeamFoot - BeamTop);
            float half = MathF.Round(float.Lerp(9f, 18f, share) / Cell) * Cell;
            batch.FillRectangle(new RectangleF(foot.X - half, foot.Y + y - BeamFoot, half * 2f, Step), shaft);
            batch.FillRectangle(new RectangleF(foot.X - (half * 0.5f), foot.Y + y - BeamFoot, half, Step), core);
        }

        ReadOnlySpan<float> pool = [12f, 18f, 21f, 18f, 12f];
        for (int row = 0; row < pool.Length; row++)
        {
            batch.FillRectangle(new RectangleF(foot.X - pool[row], foot.Y - 6f + (row * Step), pool[row] * 2f, Step), core);
        }
    }

    // Motes that turn slowly round the middle of the beam as they sink.
    private static void Dust(GeometryBatch batch, Vector2 foot, ColorRgba color, float time, int exit)
    {
        for (int i = 0; i < Motes; i++)
        {
            float seed = AmbientAnimator.Hash01(1409u, (exit * Motes) + i);
            float sink = ((time * 0.06f) + seed) % 1f;
            float turn = (time * 0.7f) + (seed * MathF.Tau * 3f);
            float out01 = 4f + (10f * AmbientAnimator.Hash01(1411u, (exit * Motes) + i));
            Vector2 at = foot + new Vector2(MathF.Cos(turn) * out01, float.Lerp(BeamTop - BeamFoot, -4f, sink) + (MathF.Sin(turn) * 3f));
            Vector2 cell = WildPixels.Snap(at, Cell);
            batch.FillRectangle(new RectangleF(cell.X, cell.Y, Cell, Cell), color with { A = (byte)(MathF.Sin(sink * MathF.PI) * 220f) });
        }
    }
}
