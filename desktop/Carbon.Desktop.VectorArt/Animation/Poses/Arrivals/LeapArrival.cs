// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>
/// In from the side turned away from the nearest player along an arc, landing with a squash and a ring of dust. What flies
/// comes down from above in a curve and does not land.
/// </summary>
internal sealed class LeapArrival : IArrivalWay
{
    private const float ArcSpan = 44f;
    private const float ArcHeight = 30f;
    private const float FallHeight = 70f;
    private const float Landing = 0.7f;

    private static readonly ColorRgba s_spray = new(188, 226, 250, 255);

    /// <inheritdoc/>
    public ArrivalFrame Pose(in ArrivalSubject subject, float k)
    {
        float p = ArrivalCurves.Share(k, 0f, Landing);
        float opacity = ArrivalCurves.Share(p, 0f, 0.22f);
        float left = 1f - p;
        if (subject.Flies)
        {
            // Comes over in a curve: sideways first, then straight down onto its place.
            Vector2 across = new(-subject.Away.Y, subject.Away.X);
            Vector2 curve = (subject.Away * (ArcSpan * left * left)) + (across * (MathF.Sin(p * MathF.PI) * 18f));
            float height = (FallHeight * left * left) - (MathF.Sin(ArrivalCurves.Share(k, Landing, 1f) * MathF.PI) * 5f);
            return ArrivalFrame.Standing with { Offset = curve, Lift = height, Opacity = opacity, Shadow = 0.45f + (0.55f * p) };
        }

        if (k < Landing)
        {
            float air = MathF.Sin(p * MathF.PI);
            float stretch = 0.14f * MathF.Abs(MathF.Cos(p * MathF.PI));
            return ArrivalFrame.Standing with
            {
                Offset = subject.Away * (ArcSpan * left),
                Lift = ArcHeight * air * (subject.IsBoss ? 1.6f : 1f),
                Scale = new Vector2(1f - (stretch * 0.6f), 1f + stretch),
                Opacity = opacity,
                Shadow = 1f - (0.5f * air),
            };
        }

        float squash = 1f - ArrivalCurves.Share(k, Landing, 1f);
        float s = squash * squash;
        return ArrivalFrame.Standing with { Scale = new Vector2(1f + (0.26f * s), 1f - (0.3f * s)) };
    }

    /// <inheritdoc/>
    public ColorRgba Ring(in ArrivalSubject subject) =>
        subject.Ground.IsWater ? s_spray : ArrivalCurves.Lighten(subject.Ground.Colour, 0.4f);

    /// <inheritdoc/>
    public void Cells(in ArrivalSubject subject, in ArrivalStyle style, float k, ref ArrivalCells cells)
    {
        if (subject.Flies)
        {
            this.Wake(in subject, k, ref cells);
            return;
        }

        float q = ArrivalCurves.Share(k, Landing, 1f);
        if (k < Landing)
        {
            return;
        }

        int count = subject.IsBoss ? 24 : 14;
        float out01 = ArrivalCurves.EaseOut(q);
        ColorRgba light = this.Ring(in subject);
        ColorRgba shade = ArrivalCurves.Darken(light, 0.3f);
        float alpha = 1f - (q * q);
        for (int i = 0; i < count; i++)
        {
            float angle = (i + (CellNoise.At(subject.Seed, i, 0) * 0.7f)) / count * MathF.Tau;
            float distance = subject.Radius * (0.9f + (out01 * (1.3f + (CellNoise.At(subject.Seed, i, 1) * 0.5f))));
            Vector2 at = ArrivalCurves.Ring(angle, distance) - new Vector2(0f, out01 * 6f * CellNoise.At(subject.Seed, i, 2));
            float size = (subject.IsBoss ? 7f : 5f) * (1f - (0.55f * q));
            cells.Add(at, size, i % 3 == 0 ? shade : light, alpha, MathF.Sin(angle) > 0f ? ArrivalLayer.Front : ArrivalLayer.Behind);
        }
    }

    // A few feathers of its own colour left in the air behind a flier.
    private void Wake(in ArrivalSubject subject, float k, ref ArrivalCells cells)
    {
        int count = subject.IsBoss ? 14 : 8;
        for (int i = 0; i < count; i++)
        {
            float born = (i + 0.5f) / count * Landing;
            float age = (k - born) / 0.35f;
            if (age is < 0f or >= 1f)
            {
                continue;
            }

            ArrivalFrame then = this.Pose(subject, born);
            Vector2 at = then.Offset - new Vector2(0f, then.Lift + (subject.Height * (0.3f + (0.4f * CellNoise.At(subject.Seed, i, 0)))));
            at += new Vector2((CellNoise.At(subject.Seed, i, 1) - 0.5f) * subject.Radius * 2.2f, age * 9f);
            cells.Add(at, subject.IsBoss ? 5f : 3.5f, i % 2 == 0 ? subject.Body : subject.Glint, 1f - age, ArrivalLayer.Behind);
        }
    }
}
