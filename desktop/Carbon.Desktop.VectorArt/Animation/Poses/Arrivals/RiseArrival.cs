// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>
/// Out of the ground: a mound grows and breaks, the figure pushes up from a fifth of its height with a small overshoot,
/// and clods of the tile fly. Over water they are drops, and foam lies where the mound would.
/// </summary>
internal sealed class RiseArrival : IArrivalWay
{
    private const float BreakAt = 0.3f;
    private const float FigureFrom = 0.26f;
    private const float FigureUp = 0.86f;
    private const float Fifth = 0.2f;
    private const float Gravity = 320f;

    private static readonly ColorRgba s_foam = new(226, 244, 255, 255);
    private static readonly ColorRgba s_drop = new(150, 208, 244, 255);
    private static readonly ColorRgba s_soil = new(126, 88, 54, 255);

    /// <inheritdoc/>
    public ArrivalFrame Pose(in ArrivalSubject subject, float k)
    {
        if (k < FigureFrom)
        {
            return ArrivalFrame.Unseen;
        }

        float up = ArrivalCurves.Share(k, FigureFrom, FigureUp);
        float shown = Fifth + ((1f - Fifth) * ArrivalCurves.Overshoot(up));
        return ArrivalFrame.Standing with { Sink = 1f - shown, Shadow = Math.Clamp(shown, 0f, 1f) };
    }

    /// <inheritdoc/>
    public ColorRgba Ring(in ArrivalSubject subject) =>
        subject.Ground.IsWater ? s_foam : ArrivalCurves.Darken(subject.Ground.Colour, 0.55f);

    /// <inheritdoc/>
    public void Cells(in ArrivalSubject subject, in ArrivalStyle style, float k, ref ArrivalCells cells)
    {
        this.Hole(in subject, k, ref cells);
        if (subject.Ground.IsWater)
        {
            this.Foam(in subject, k, ref cells);
        }
        else
        {
            this.Mound(in subject, k, ref cells);
        }

        this.Clods(in subject, k, ref cells);
    }

    // The dark it comes out of: a round patch, open while the figure is on its way.
    private void Hole(in ArrivalSubject subject, float k, ref ArrivalCells cells)
    {
        float open = ArrivalCurves.EaseOut(ArrivalCurves.Share(k, 0.12f, BreakAt)) * (1f - ArrivalCurves.Share(k, 0.8f, 1f));
        if (open <= 0f)
        {
            return;
        }

        ColorRgba dark = subject.Ground.IsWater
            ? ArrivalCurves.Darken(subject.Ground.Colour, 0.5f)
            : ArrivalCurves.Darken(subject.Ground.Colour, 0.72f);
        ArrivalCurves.Pool(subject.Radius * 1.25f * open, dark, 0.85f, ref cells);
    }

    // Lumps of the tile heaped where it breaks through: one heap that grows, then two halves thrown apart.
    private void Mound(in ArrivalSubject subject, float k, ref ArrivalCells cells)
    {
        int count = subject.IsBoss ? 16 : 8;
        float grow = ArrivalCurves.EaseOut(ArrivalCurves.Share(k, 0f, BreakAt));
        float split = ArrivalCurves.EaseOut(ArrivalCurves.Share(k, BreakAt, BreakAt + 0.25f));
        float alpha = 1f - ArrivalCurves.Share(k, 0.82f, 1f);
        float size = subject.IsBoss ? 9f : 6.5f;
        for (int i = 0; i < count; i++)
        {
            float along = ((i + 0.5f) / count * 2f) - 1f;
            float jitter = CellNoise.At(subject.Seed, i, 0);
            float side = along < 0f ? -1f : 1f;
            float x = (along * subject.Radius * 1.35f * (0.55f + (0.45f * grow))) + (side * split * subject.Radius * 0.55f);
            float heap = (1f - (along * along)) * subject.Radius * 0.95f * grow * (1f - (0.65f * split));
            float y = (-heap * (0.45f + (0.55f * jitter))) + ((i & 1) == 0 ? 0f : size * 0.5f);
            // The turf on top keeps the tile's colour; under it the heap is soil.
            ColorRgba soil = ColorRgba.MixKeepingAlpha(subject.Ground.Colour, s_soil, 0.62f);
            ColorRgba colour = (i % 3) switch
            {
                0 => ArrivalCurves.Lighten(subject.Ground.Colour, 0.22f),
                1 => soil,
                _ => ArrivalCurves.Darken(soil, 0.35f),
            };
            cells.Add(new Vector2(x, y), size * (0.75f + (0.5f * jitter)), size * (0.6f + (0.3f * jitter)), colour, alpha * MathF.Min(1f, grow * 3f), ArrivalLayer.Front);
        }
    }

    private void Foam(in ArrivalSubject subject, float k, ref ArrivalCells cells)
    {
        int count = subject.IsBoss ? 20 : 12;
        float spread = 0.6f + (ArrivalCurves.EaseOut(k) * 1.1f);
        float alpha = ArrivalCurves.Share(k, 0f, 0.15f) * (1f - ArrivalCurves.Share(k, 0.7f, 1f));
        for (int i = 0; i < count; i++)
        {
            float angle = (i + (CellNoise.At(subject.Seed, i, 0) * 0.5f)) / count * MathF.Tau;
            Vector2 at = ArrivalCurves.Ring(angle, subject.Radius * 1.3f * spread);
            cells.Add(at, subject.IsBoss ? 6f : 4f, 2.5f, s_foam, alpha, at.Y > 0f ? ArrivalLayer.Front : ArrivalLayer.Behind);
        }
    }

    private void Clods(in ArrivalSubject subject, float k, ref ArrivalCells cells)
    {
        float since = (k - BreakAt) * subject.Duration;
        if (since < 0f)
        {
            return;
        }

        int count = subject.IsBoss ? 16 : 8;
        float alpha = 1f - ArrivalCurves.Share(since, 0.25f, 0.42f);
        float power = subject.IsBoss ? 1.45f : 1f;
        for (int i = 0; i < count; i++)
        {
            float side = (i & 1) == 0 ? -1f : 1f;
            float vx = side * (18f + (CellNoise.At(subject.Seed, i, 1) * 52f)) * power;
            float vy = -(55f + (CellNoise.At(subject.Seed, i, 2) * 65f)) * power;
            float rest = (CellNoise.At(subject.Seed, i, 3) - 0.3f) * subject.Radius * 0.5f;
            float y = (vy * since) + (0.5f * Gravity * since * since);
            Vector2 at = new((side * subject.Radius * 0.5f) + (vx * since), MathF.Min(y, rest));
            float size = (subject.IsBoss ? 5f : 3.5f) * (0.7f + (CellNoise.At(subject.Seed, i, 4) * 0.6f));
            ColorRgba colour = subject.Ground.IsWater
                ? (i % 3 == 0 ? s_foam : s_drop)
                : (i % 3 == 0 ? ArrivalCurves.Lighten(subject.Ground.Colour, 0.25f) : ColorRgba.MixKeepingAlpha(subject.Ground.Colour, s_soil, 0.7f));
            cells.Add(at, size, colour, alpha, ArrivalLayer.Front);
        }
    }
}
