// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>A ring of pixel flame opens, the figure stands in it as a dark shape and takes on its colours.</summary>
internal sealed class BurnArrival : IArrivalWay
{
    private static readonly ColorRgba s_fire = new(255, 154, 60, 255);
    private static readonly ColorRgba s_heart = new(255, 218, 110, 255);
    private static readonly ColorRgba s_deep = new(214, 72, 34, 255);
    private static readonly ColorRgba s_scorch = new(34, 18, 24, 255);

    /// <inheritdoc/>
    public ArrivalFrame Pose(in ArrivalSubject subject, float k)
    {
        float there = ArrivalCurves.Share(k, 0.14f, 0.36f);
        if (there <= 0f)
        {
            return ArrivalFrame.Unseen;
        }

        float shade = 1f - ArrivalCurves.Smooth(ArrivalCurves.Share(k, 0.48f, 0.9f));
        return ArrivalFrame.Standing with { Opacity = there, Shade = shade, Shadow = there };
    }

    /// <inheritdoc/>
    public ColorRgba Ring(in ArrivalSubject subject) => s_fire;

    /// <inheritdoc/>
    public void Cells(in ArrivalSubject subject, in ArrivalStyle style, float k, ref ArrivalCells cells)
    {
        float open = ArrivalCurves.EaseOut(ArrivalCurves.Share(k, 0f, 0.3f));
        float burn = ArrivalCurves.Share(k, 0f, 0.14f) * (1f - ArrivalCurves.Smooth(ArrivalCurves.Share(k, 0.7f, 1f)));
        float radius = subject.Radius * 1.9f * open;
        ArrivalCurves.Pool(radius, s_scorch, 0.62f * ArrivalCurves.Share(k, 0.05f, 0.25f) * (1f - ArrivalCurves.Share(k, 0.85f, 1f)), ref cells);

        int flames = subject.IsBoss ? 22 : 12;
        float width = subject.IsBoss ? 5.5f : 4f;
        float tall = subject.IsBoss ? 20f : 12f;
        float time = style.ReduceFlashes ? 0f : subject.Seconds;
        for (int i = 0; i < flames && burn > 0f; i++)
        {
            float angle = (i + (CellNoise.At(subject.Seed, i, 0) * 0.4f)) / flames * MathF.Tau;
            Vector2 foot = ArrivalCurves.Ring(angle, radius);
            float flicker = 0.72f + (0.28f * MathF.Sin((time * 23f) + (i * 1.9f)));
            float height = tall * (0.45f + (0.55f * CellNoise.At(subject.Seed, i, 1))) * burn * flicker;
            ArrivalLayer layer = foot.Y > 0f ? ArrivalLayer.Front : ArrivalLayer.Behind;
            cells.Add(foot - new Vector2(0f, height * 0.3f), width, height * 0.6f, i % 3 == 0 ? s_deep : s_fire, burn, layer);
            cells.Add(foot - new Vector2(0f, height * 0.78f), width * 0.55f, height * 0.36f, s_heart, burn, layer);
        }

        this.Embers(in subject, k, ref cells);
    }

    private void Embers(in ArrivalSubject subject, float k, ref ArrivalCells cells)
    {
        int count = subject.IsBoss ? 12 : 6;
        for (int i = 0; i < count; i++)
        {
            float born = 0.15f + (CellNoise.At(subject.Seed, i, 2) * 0.55f);
            float age = (k - born) / 0.35f;
            if (age is < 0f or >= 1f)
            {
                continue;
            }

            Vector2 at = ArrivalCurves.Ring(CellNoise.At(subject.Seed, i, 3) * MathF.Tau, subject.Radius * 1.5f)
                - new Vector2(0f, (subject.Height * 0.2f) + (age * subject.Height * 0.9f));
            cells.Add(at, subject.IsBoss ? 3.5f : 2.5f, i % 2 == 0 ? s_heart : s_fire, 1f - (age * age), ArrivalLayer.Front);
        }
    }
}
