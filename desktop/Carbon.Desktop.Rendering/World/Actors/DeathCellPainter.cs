// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// The squares a dying body gives off. Each is a pure function of the death, its number and its age, so nothing is kept
/// between frames; a frame draws at most <see cref="FrameBudget"/> of them.
/// </summary>
internal sealed class DeathCellPainter
{
    /// <summary>Squares one frame may draw over all dying monsters.</summary>
    public const int FrameBudget = 160;

    private const float CellUnits = 3f;
    private const float RiseSeconds = 0.3f;
    private const float BurstSeconds = 0.25f;
    private const float DustSeconds = 0.4f;

    private static readonly ColorRgba s_ink = new(20, 24, 36, 255);
    private static readonly ColorRgba s_dustLight = new(200, 184, 148, 255);
    private static readonly ColorRgba s_dustShade = new(143, 127, 98, 255);
    private static readonly ColorRgba s_spray = new(191, 212, 230, 255);

    private const int BodyCells = 10;
    private const int BossBurstCells = 10;
    private const int BossDustCells = 16;
    private const int BossCrumbleCells = 24;

    private int _left = FrameBudget;

    /// <summary>Starts a new frame's budget.</summary>
    public void BeginFrame() => _left = FrameBudget;

    /// <summary>
    /// Draws what the death <paramref name="timeline"/> gives off <paramref name="t"/> seconds in: the squares of a body as
    /// it goes; for a boss also its bursts while it staggers and the dust of its landing.
    /// </summary>
    public void Draw(GeometryBatch batch, in MonsterDeathTimeline timeline, float t, Vector2 foot, float radius, float height, bool water, ImpactMaterial material, ulong id)
    {
        if (!timeline.Breaks)
        {
            return;
        }

        if (!timeline.IsBoss)
        {
            this.Rise(batch, foot, radius * 3f, height * 0.35f, BodyCells + (int)(id % 5UL), t - timeline.FadeSeconds, material, id);
            return;
        }

        for (int burst = 0; burst < MonsterDeathTimeline.BossBursts; burst++)
        {
            this.Burst(batch, foot - new Vector2(0f, height * (0.35f + (0.2f * burst))), radius * 2f, BossBurstCells,
                t - MonsterDeathTimeline.BossBurstSeconds(burst), material, id + (ulong)burst);
        }

        this.Dust(batch, foot, radius * 4f, BossDustCells, t - timeline.LandSeconds, water, id);
        this.Rise(batch, foot, radius * 4f, height * 0.35f, BossCrumbleCells / 2, t - timeline.FadeSeconds, material, id);
        this.Rise(batch, foot, radius * 4f, height * 0.35f, BossCrumbleCells / 2, t - timeline.FadeSeconds - 0.25f, material, ~id);
    }

    // Squares of a body's colours rising out of the box it lies in.
    private void Rise(GeometryBatch batch, Vector2 foot, float width, float height, int count, float age, ImpactMaterial material, ulong seed)
    {
        float pixel = WildPixels.Of(batch);
        for (int i = 0; i < count; i++)
        {
            float t = age - (i % 4 * 0.02f);
            if (t < 0f || t >= RiseSeconds)
            {
                continue;
            }

            Vector2 at = foot + new Vector2(
                (Noise(seed, i, 0) - 0.5f) * width,
                -(Noise(seed, i, 1) * height) - ((18f + (Noise(seed, i, 2) * 26f)) * t));
            this.Cell(batch, at, ShadeOf(material, i), t < RiseSeconds * 0.55f ? (byte)255 : (byte)150, pixel);
        }
    }

    // One burst of squares flying out of a point.
    private void Burst(GeometryBatch batch, Vector2 centre, float reach, int count, float age, ImpactMaterial material, ulong seed)
    {
        if (age < 0f || age >= BurstSeconds)
        {
            return;
        }

        float pixel = WildPixels.Of(batch);
        float k = age / BurstSeconds;
        float out01 = 1f - ((1f - k) * (1f - k));
        for (int i = 0; i < count; i++)
        {
            float angle = (i + (Noise(seed, i, 0) * 0.6f)) / count * MathF.Tau;
            float distance = reach * (0.35f + (out01 * (0.55f + (Noise(seed, i, 1) * 0.45f))));
            Vector2 at = centre + new Vector2(MathF.Cos(angle) * distance, (MathF.Sin(angle) * distance * 0.7f) + (14f * k * k));
            this.Cell(batch, at, ShadeOf(material, i), k < 0.6f ? (byte)255 : (byte)150, pixel);
        }
    }

    // Squares of dust, or of spray over water, spreading along the ground.
    private void Dust(GeometryBatch batch, Vector2 foot, float reach, int count, float age, bool water, ulong seed)
    {
        if (age < 0f || age >= DustSeconds)
        {
            return;
        }

        float pixel = WildPixels.Of(batch);
        float k = age / DustSeconds;
        float out01 = 1f - ((1f - k) * (1f - k));
        for (int i = 0; i < count; i++)
        {
            float side = (i & 1) == 0 ? -1f : 1f;
            float distance = reach * (0.55f + (Noise(seed, i, 0) * 0.45f)) * (0.45f + (0.75f * out01));
            Vector2 at = foot + new Vector2(side * distance, ((Noise(seed, i, 1) - 0.5f) * 10f) - (7f * out01 * Noise(seed, i, 2)));
            ColorRgba colour = water ? s_spray : (i % 3 == 0 ? s_dustShade : s_dustLight);
            this.Cell(batch, at, colour, k < 0.55f ? (byte)255 : (byte)140, pixel);
        }
    }

    private static ColorRgba ShadeOf(ImpactMaterial material, int index) =>
        index % 3 == 0 ? ImpactMaterialColors.Glint(material) : ImpactMaterialColors.Body(material);

    // A number in [0, 1) that depends only on whose square this is.
    private static float Noise(ulong seed, int index, int channel)
    {
        ulong x = unchecked((seed * 0x9E3779B97F4A7C15UL) + ((ulong)((index * 3) + channel + 1) * 0xBF58476D1CE4E5B9UL));
        x ^= x >> 31;
        x = unchecked(x * 0x94D049BB133111EBUL);
        return (x >> 40) / (float)(1UL << 24);
    }

    // A square of two cells with a one-pixel outline under it.
    private void Cell(GeometryBatch batch, Vector2 centre, ColorRgba colour, byte alpha, float pixel)
    {
        if (_left <= 0)
        {
            return;
        }

        _left--;
        float size = WildPixels.Length(CellUnits, pixel);
        WildPixels.Box(batch, centre, size + (pixel * 2f), size + (pixel * 2f), s_ink.WithAlpha((byte)(alpha * 3 / 4)), pixel);
        WildPixels.Box(batch, centre, size, size, colour.WithAlpha(alpha), pixel);
    }
}
