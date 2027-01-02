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
/// The two ways of the underworld (ADR-227 D1): a cold glow and pale motes breathing out of the shaft, and a warm light falling from
/// above on the ascent. In the first moment after a climb, grit comes down the way the hero came down, or cold breath comes up out
/// of the one they climbed from. Allocation-free.
/// </summary>
internal static class DeepWayLights
{
    /// <summary>How long the moment of a climb lasts, in seconds.</summary>
    public const float Climb = 1.8f;

    private const float GlowSpan = 150f;
    private const float Cell = 1.5f;
    private const int Motes = 22;
    private const float MouthHalfWidth = 14f;
    private const float Rise = 58f;
    private const int Grit = 22;
    private const int Puffs = 20;

    // A way farther from the hero than this is not the one they came by.
    private const float CameBy = 160f;

    private static readonly ColorRgba s_below = new(110, 210, 220, 255);
    private static readonly ColorRgba s_mote = new(205, 248, 246, 255);
    private static readonly ColorRgba s_above = new(255, 214, 150, 255);
    private static readonly ColorRgba s_stone = new(190, 172, 148, 255);

    /// <summary>
    /// Draws the ways in view and adds their light. <paramref name="arrived"/> is the seconds since the hero came to this place under
    /// the ground.
    /// </summary>
    public static void Draw(
        GeometryBatch batch, List<PointLight> lights, ReadOnlySpan<(int Tx, int Ty)> shafts, ReadOnlySpan<(int Tx, int Ty)> ascents,
        float tileSize, in ViewBounds view, Vector2 hero, float arrived, float time, bool reduceMotion, bool collectLights)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(lights);
        CaveExitDaylight.Shine(batch, lights, ascents, tileSize, in view, s_above, 0.9f, time, reduceMotion, collectLights);
        ViewBounds near = view.Grown(GlowSpan);
        bool climbed = !reduceMotion && arrived < Climb;
        float clock = reduceMotion ? 0f : time;
        float breath = reduceMotion ? 0f : MathF.Sin(time * 1.3f);
        for (int i = 0; i < shafts.Length; i++)
        {
            (int tx, int ty) = shafts[i];
            Vector2 heart = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
            if (!near.Holds(heart))
            {
                continue;
            }

            Breath(batch, heart, clock, i);
            float flare = 0f;
            if (climbed && Vector2.DistanceSquared(heart, hero) < CameBy * CameBy)
            {
                Rising(batch, heart, arrived / Climb);
                flare = 1f - (arrived / Climb);
            }

            if (collectLights)
            {
                lights.Add(new PointLight(heart, GlowSpan * (1f + (0.4f * flare)), s_below, 0.75f + (0.15f * breath) + (0.4f * flare)));
            }
        }

        if (!climbed)
        {
            return;
        }

        foreach ((int tx, int ty) in ascents)
        {
            Vector2 foot = new((tx + 0.5f) * tileSize, (ty * tileSize) + 27f);
            if (near.Holds(foot) && Vector2.DistanceSquared(foot, hero) < CameBy * CameBy)
            {
                Falling(batch, foot, arrived / Climb);
            }
        }
    }

    // Grit shaken loose by the climb, coming down the beam, and the dust it raises where it lands.
    private static void Falling(GeometryBatch batch, Vector2 foot, float share)
    {
        for (int i = 0; i < Grit; i++)
        {
            float seed = AmbientAnimator.Hash01(2207u, i);
            float fall = (share - (0.45f * seed)) * 2.4f;
            if (fall < 0f)
            {
                continue;
            }

            float across = (AmbientAnimator.Hash01(2209u, i) - 0.5f) * 30f;
            if (fall < 1f)
            {
                Vector2 cell = WildPixels.Snap(foot + new Vector2(across, float.Lerp(-90f, 0f, fall * fall)), Cell);
                batch.FillRectangle(new RectangleF(cell.X, cell.Y, Cell * 2f, Cell * 2f), s_stone);
            }
            else if (fall < 1.6f)
            {
                float spread = (fall - 1f) / 0.6f;
                Vector2 cell = WildPixels.Snap(foot + new Vector2(across * (1f + spread), -4f * spread), Cell);
                byte alpha = (byte)((1f - spread) * 150f);
                batch.FillRectangle(new RectangleF(cell.X - Cell, cell.Y, Cell * 3f, Cell), s_above with { A = alpha });
            }
        }
    }

    // The cold of the deep coming up after the hero.
    private static void Rising(GeometryBatch batch, Vector2 heart, float share)
    {
        for (int i = 0; i < Puffs; i++)
        {
            float seed = AmbientAnimator.Hash01(2213u, i);
            float rise = (share - (0.4f * seed)) * 1.8f;
            if (rise is < 0f or >= 1f)
            {
                continue;
            }

            float across = (AmbientAnimator.Hash01(2217u, i) - 0.5f) * 28f;
            Vector2 at = heart + new Vector2(across * (1f + rise), -54f * rise * (2f - rise));
            Vector2 cell = WildPixels.Snap(at, Cell);
            byte alpha = (byte)((1f - rise) * 150f);
            batch.FillRectangle(new RectangleF(cell.X, cell.Y, Cell * 2f, Cell * 2f), s_below with { A = alpha });
        }
    }

    // The cold air coming up the shaft: pale motes that lift out of the mouth, drift aside and are gone.
    private static void Breath(GeometryBatch batch, Vector2 heart, float time, int shaft)
    {
        for (int i = 0; i < Motes; i++)
        {
            int seed = (shaft * Motes) + i;
            float rise = ((time * float.Lerp(0.18f, 0.32f, AmbientAnimator.Hash01(1423u, seed))) + AmbientAnimator.Hash01(1427u, seed)) % 1f;
            float aside = ((AmbientAnimator.Hash01(1429u, seed) * 2f) - 1f) * MouthHalfWidth;
            float drift = MathF.Sin((rise * MathF.Tau) + seed) * 2.5f;
            Vector2 cell = WildPixels.Snap(heart + new Vector2(aside + drift, 2f - (rise * Rise)), Cell);
            float size = i % 3 == 0 ? Cell * 3f : Cell * 2f;
            byte alpha = (byte)(MathF.Sin(rise * MathF.PI) * 235f);
            batch.FillRectangle(new RectangleF(cell.X, cell.Y, size, size), s_mote with { A = alpha });
        }
    }
}
