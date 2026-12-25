// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>Squares of its own body draw in along a spiral and become the figure, which fills in from below.</summary>
internal sealed class GatherArrival : IArrivalWay
{
    private const float Flight = 0.55f;
    private const float Spread = 0.3f;
    private const float FillFrom = 0.34f;
    private const float FillTo = 0.9f;
    private const float Turns = 3.2f;

    /// <inheritdoc/>
    public ArrivalFrame Pose(in ArrivalSubject subject, float k)
    {
        float filled = ArrivalCurves.Smooth(ArrivalCurves.Share(k, FillFrom, FillTo));
        if (filled <= 0f)
        {
            return ArrivalFrame.Unseen;
        }

        float settle = MathF.Sin(ArrivalCurves.Share(k, FillTo, 1f) * MathF.PI) * 0.07f;
        return ArrivalFrame.Standing with { Reveal = filled, Scale = new Vector2(1f - settle, 1f + settle), Shadow = 0.4f + (0.6f * filled) };
    }

    /// <inheritdoc/>
    public ColorRgba Ring(in ArrivalSubject subject) => subject.Body;

    /// <inheritdoc/>
    public void Cells(in ArrivalSubject subject, in ArrivalStyle style, float k, ref ArrivalCells cells)
    {
        int count = subject.IsBoss ? 34 : 18;
        float radius = subject.Radius * 3f;
        for (int i = 0; i < count; i++)
        {
            float start = CellNoise.At(subject.Seed, i, 0) * Spread;
            float q = (k - start) / Flight;
            if (q is <= 0f or >= 1f)
            {
                continue;
            }

            float angle = ((i + CellNoise.At(subject.Seed, i, 1)) / count * MathF.Tau) + (Turns * q);
            float left = MathF.Pow(1f - q, 1.25f);
            float target = subject.Height * (0.08f + (CellNoise.At(subject.Seed, i, 2) * 0.62f));
            Vector2 at = ArrivalCurves.Ring(angle, (radius * left) + (subject.Radius * 0.25f * q)) - new Vector2(0f, target * q * q);
            float size = (subject.IsBoss ? 7f : 4.5f) * (0.65f + (CellNoise.At(subject.Seed, i, 3) * 0.6f));
            ColorRgba colour = i % 4 == 0 ? subject.Glint : i % 4 == 1 ? ArrivalCurves.Darken(subject.Body, 0.3f) : subject.Body;
            cells.Add(at, size, colour, MathF.Min(1f, q * 5f), MathF.Sin(angle) > 0f ? ArrivalLayer.Front : ArrivalLayer.Behind);
        }

        // The pool it rises from.
        float pool = MathF.Sin(ArrivalCurves.Share(k, 0.15f, 1f) * MathF.PI);
        float half = subject.Radius * 1.3f * pool;
        float row = MathF.Max(2f, subject.Radius * 0.22f);
        cells.Add(new Vector2(0f, -row), half * 1.3f, row, subject.Body, 0.35f * pool, ArrivalLayer.Ground);
        cells.Add(Vector2.Zero, half * 2f, row, subject.Body, 0.5f * pool, ArrivalLayer.Ground);
        cells.Add(new Vector2(0f, row), half * 1.3f, row, subject.Body, 0.35f * pool, ArrivalLayer.Ground);
    }
}
