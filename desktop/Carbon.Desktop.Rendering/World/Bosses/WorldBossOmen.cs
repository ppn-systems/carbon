// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Bosses;

/// <summary>
/// What the ground shows where the world boss will rise (ADR-134), as squares that depend on nothing but the time left:
/// a ring of broken cells that widens, motes in the boss's colour, pebbles that jump and at the end light from the cracks.
/// </summary>
internal static class WorldBossOmen
{
    /// <summary>Seconds before the appearance from which the ring shows.</summary>
    public const float ShownFrom = 600f;

    /// <summary>Seconds after the appearance by which the ring is gone.</summary>
    public const float GoneAfter = 3f;

    /// <summary>Squares the omen may use.</summary>
    public const int Budget = 200;

    private const float WideFrom = 300f;
    private const float PebblesFrom = 60f;
    private const float LightFrom = 10f;
    private const float NarrowRadius = 48f;
    private const float WideRadius = 80f;
    private const float Flatten = 0.5f;
    private const int Pieces = 72;
    private const int Motes = 14;
    private const int Pebbles = 10;
    private const int Rays = 9;

    /// <summary>Whether anything shows with <paramref name="left"/> seconds to go; negative is after the boss rose.</summary>
    public static bool Shows(float left) => left <= ShownFrom && left > -GoneAfter;

    /// <summary>Writes the squares for <paramref name="left"/> seconds to go, around the appearance.</summary>
    /// <param name="left">Seconds until the boss rises.</param>
    /// <param name="ground">The colour of the ground.</param>
    /// <param name="species">The colour of the boss that is coming.</param>
    /// <param name="style">What the player asked to hold back.</param>
    /// <param name="cells">Where the squares go.</param>
    public static void Cells(float left, ColorRgba ground, ColorRgba species, in ArrivalStyle style, ref ArrivalCells cells)
    {
        if (!Shows(left))
        {
            return;
        }

        float wide = Math.Clamp((WideFrom - left) / 2f, 0f, 1f);
        float radius = NarrowRadius + ((WideRadius - NarrowRadius) * wide);
        float fade = left < 0f ? 1f + (left / GoneAfter) : Math.Clamp((ShownFrom - left) / 2f, 0f, 1f);
        ColorRgba crack = Mix(ground, new ColorRgba(14, 10, 14, 255), 0.7f);
        ColorRgba lip = Mix(ground, new ColorRgba(255, 250, 235, 255), 0.3f);
        float light = left <= LightFrom && left > -GoneAfter ? Math.Clamp((LightFrom - left) / LightFrom, 0f, 1f) : 0f;

        // The broken ring: a jagged line of squares that touch, with a gap every twelfth, and short cracks running off it.
        int pieces = wide > 0.5f ? Pieces : Pieces * 2 / 3;
        ColorRgba line = light > 0f ? Mix(crack, species, 0.35f + (0.65f * light)) : crack;
        for (int i = 0; i < pieces; i++)
        {
            if (i % 12 == 11)
            {
                continue;
            }

            float angle = (i + 0.5f) / pieces * MathF.Tau;
            float jag = 1f + (((i & 1) == 0 ? 0.035f : -0.035f) * (0.4f + CellNoise.At(1UL, i, 1)));
            Vector2 at = Ring(angle, radius * jag);
            cells.Add(at, 6.5f, 4f, line, fade, ArrivalLayer.Ground);
            if (i % 2 == 0)
            {
                cells.Add(at + new Vector2(0f, 3.6f), 5f, 1.8f, lip, fade * 0.75f, ArrivalLayer.Ground);
            }

            if (i % 12 == 4)
            {
                float outward = CellNoise.At(1UL, i, 2) > 0.5f ? 1f : -1f;
                for (int step = 1; step <= 3; step++)
                {
                    float share = 1f + (outward * step * 0.11f);
                    cells.Add(Ring(angle + (0.035f * step * ((step & 1) == 0 ? -1f : 1f)), radius * share), 5.5f - step, 3.4f - (0.5f * step), line, fade, ArrivalLayer.Ground);
                }
            }
        }

        float time = -left;
        if (light > 0f)
        {
            float pulse = style.ReduceFlashes ? 1f : 0.75f + (0.25f * MathF.Sin(time * 9f));
            ColorRgba glow = Mix(species, new ColorRgba(255, 246, 214, 255), 0.55f);
            for (int i = 0; i < Rays; i++)
            {
                float angle = (i + CellNoise.At(2UL, i, 0)) / Rays * MathF.Tau;
                Vector2 foot = Ring(angle, radius * (0.25f + (0.65f * CellNoise.At(2UL, i, 1))));
                float height = (8f + (26f * CellNoise.At(2UL, i, 2))) * light * pulse;
                cells.Add(foot, 7f, 3f, glow, light * fade, ArrivalLayer.Ground);
                cells.Add(foot - new Vector2(0f, height * 0.5f), 3f, height, glow, 0.6f * light * fade, ArrivalLayer.Front);
            }
        }

        if (style.Low)
        {
            return;
        }

        if (wide > 0f)
        {
            for (int i = 0; i < Motes; i++)
            {
                float life = 2.2f + CellNoise.At(3UL, i, 0);
                float age = ((time / life) + CellNoise.At(3UL, i, 1)) % 1f;
                age = age < 0f ? age + 1f : age;
                Vector2 foot = Ring(CellNoise.At(3UL, i, 2) * MathF.Tau, radius * (0.2f + (0.8f * CellNoise.At(3UL, i, 3))));
                float alpha = MathF.Sin(age * MathF.PI) * wide * fade;
                cells.Add(foot - new Vector2(0f, age * 34f), 3f, 3f, i % 3 == 0 ? Mix(species, new ColorRgba(255, 255, 255, 255), 0.45f) : species, alpha, ArrivalLayer.Front);
            }
        }

        // In the last minute the pebbles jump once every two seconds.
        float beat = ((time % 2f) + 2f) % 2f;
        if (left <= PebblesFrom && left > 0f && !style.ReduceMotion)
        {
            float hop = beat < 0.35f ? MathF.Sin(beat / 0.35f * MathF.PI) * 9f : 0f;
            ColorRgba stone = Mix(ground, new ColorRgba(14, 10, 14, 255), 0.35f);
            for (int i = 0; i < Pebbles; i++)
            {
                float angle = (i + CellNoise.At(4UL, i, 0)) / Pebbles * MathF.Tau;
                Vector2 foot = Ring(angle, radius * (0.35f + (0.8f * CellNoise.At(4UL, i, 1))));
                cells.Add(foot - new Vector2(0f, hop * (0.5f + CellNoise.At(4UL, i, 2))), 3.5f, 3f, stone, fade, ArrivalLayer.Front);
            }
        }
    }

    private static Vector2 Ring(float angle, float radius) => new(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius * Flatten);

    private static ColorRgba Mix(ColorRgba from, ColorRgba to, float share) => new(
        (byte)(from.R + ((to.R - from.R) * share)),
        (byte)(from.G + ((to.G - from.G) * share)),
        (byte)(from.B + ((to.B - from.B) * share)),
        from.A);
}
