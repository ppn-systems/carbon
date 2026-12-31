// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Desktop.Rendering.World.Structures.Lighting;

/// <summary>
/// What moves on a hot spring (ADR-213 D5): light on the water and a veil of steam at its back, drawn under the figures,
/// and faint threads of steam over them.
/// Both are pure functions of the time and allocate nothing.
/// </summary>
internal static class SpringPainter
{
    private const int Glints = 7;
    private const float GlintSeconds = 2.8f;
    private const int Veils = 9;
    private const int SideVeils = 4;
    private const float VeilSeconds = 6.5f;
    private const int Wisps = 7;
    private const float SteamSeconds = 5.5f;
    private const float SteamRise = 46f;

    private static readonly ColorRgba s_glint = new(0xD6, 0xFB, 0xF2);
    private static readonly ColorRgba s_steam = new(0xF4, 0xFA, 0xFF);

    /// <summary>Draws the light lying on the water of the pool whose top-left corner is <paramref name="corner"/>.</summary>
    public static void DrawWater(GeometryBatch batch, Vector2 corner, float scale, float cell, float time, float seed, bool still)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < Glints; i++)
        {
            float turns = still ? 0f : (time / GlintSeconds) + (i / (float)Glints);
            float age = still ? 0.5f : AmbientAnimator.Frac(turns);
            uint place = (uint)(still ? i : ((int)turns * Glints) + i);
            Vector2 at = InWater(seed, place);
            Vector2 snapped = WildPixels.Snap(corner + ((at + new Vector2(age * 4f, 0f)) * scale), cell);
            batch.FillRectangle(
                new RectangleF(snapped.X, snapped.Y, cell * (i % 2 == 0 ? 4f : 2f), cell),
                s_glint.WithAlphaFactor(0.55f * MathF.Sin(age * MathF.PI)));
        }
    }

    /// <summary>
    /// Draws the low veil of steam that lies along the back of the pool and spills over its rim. It goes under the
    /// figures, so however thick it is, no bather is lost in it.
    /// </summary>
    public static void DrawVeil(GeometryBatch batch, Vector2 corner, float scale, float time, float seed, in WindField wind)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < Veils; i++)
        {
            float across = (i + 0.5f) / Veils;
            float x = 30f + (across * ((SpringPool.Width * 32f) - 60f));
            float turns = (time / VeilSeconds) + (i * 0.618f) + seed;
            float age = AmbientAnimator.Frac(turns);
            Vector2 at = corner + (new Vector2(x + (MathF.Sin((time * 0.45f) + i) * 9f), TopOfWater(x) + 10f - (age * 30f)) * scale);
            at.X += SmokeDrift.Of(in wind, at, age * VeilSeconds) * 0.5f;
            float strength = 0.3f + (0.45f * MathF.Sin(age * MathF.PI));
            Puff(batch, at, (27f + (12f * age)) * scale, strength, 0.5f);
            Puff(batch, at + (new Vector2(9f, -13f - (9f * age)) * scale), (15f + (6f * age)) * scale, strength * 0.6f, 0.65f);
        }

        // Thinner along the two sides.
        for (int i = 0; i < SideVeils; i++)
        {
            float age = AmbientAnimator.Frac((time / VeilSeconds) + (i * 0.37f) + seed);
            bool east = (i & 1) != 0;
            Vector2 at = corner + (new Vector2(east ? 188f - (i * 3f) : 44f + (i * 3f), 62f + (i * 14f) - (age * 20f)) * scale);
            at.X += SmokeDrift.Of(in wind, at, age * VeilSeconds) * 0.5f;
            Puff(batch, at, 26f * scale, 0.15f + (0.35f * MathF.Sin(age * MathF.PI)), 0.55f);
        }
    }

    /// <summary>Draws the few faint threads of steam that rise in front of everything.</summary>
    public static void DrawSteam(GeometryBatch batch, Vector2 corner, float scale, float time, float seed, in WindField wind)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (int i = 0; i < Wisps; i++)
        {
            float turns = (time / SteamSeconds) + (i / (float)Wisps) + seed;
            float age = AmbientAnimator.Frac(turns);
            Vector2 from = corner + (InWater(seed, (uint)((((int)turns) * Wisps) + i)) * scale);
            float sway = MathF.Sin((age * 4f) + (i * 1.7f)) * 5f;
            float drift = SmokeDrift.Of(in wind, from, age * SteamSeconds);
            Vector2 at = from + (new Vector2(sway, -age * SteamRise) * scale) + new Vector2(drift, 0f);
            Puff(batch, at, (12f + (12f * age)) * scale, 0.36f * MathF.Sin(age * MathF.PI), 0.6f);
        }
    }

    // A soft shape with no edge: full in the middle, gone at the rim.
    private static void Puff(GeometryBatch batch, Vector2 at, float radius, float alpha, float squash) =>
        batch.FillRadialGradient(at, radius, s_steam.WithAlphaFactor(alpha), s_steam.WithAlphaFactor(0f), 20, squash);

    // The upper edge of the water at a column of the pool's art.
    private static float TopOfWater(float x)
    {
        float y = 0f;
        while (y < SpringPool.Height * 16f && !SpringPool.Covers(x, y))
        {
            y += 4f;
        }

        return y;
    }

    // A point of the pool's water, in the units of its art; the middle of the pool when eight draws all miss.
    private static Vector2 InWater(float seed, uint index)
    {
        uint salt = (uint)(seed * 65_536f);
        for (int draw = 0; draw < 8; draw++)
        {
            int roll = (int)((index * 16u) + (uint)draw);
            float x = AmbientAnimator.Hash01(salt, roll) * SpringPool.Width * 32f;
            float y = AmbientAnimator.Hash01(salt + 1u, roll) * SpringPool.Height * 32f;
            if (SpringPool.Covers(x, y) && SpringPool.Covers(x + 14f, y))
            {
                return new Vector2(x, y);
            }
        }

        return new Vector2(100f, 80f);
    }
}
