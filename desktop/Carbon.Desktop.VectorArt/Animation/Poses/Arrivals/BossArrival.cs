// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>
/// What every boss does around its way of arriving: the ground tells it with cracks and jumping pebbles, and after it has
/// come it straightens up with a thump and a ring of dust.
/// </summary>
internal static class BossArrival
{
    private const int Pebbles = 8;
    private const int ThumpClumps = 8;
    private const float StraightenSeconds = 0.25f;
    private const float ThumpDustSeconds = 0.4f;

    /// <summary>The figure as a boss holds it: hunched until the thump, then straightening past upright.</summary>
    public static ArrivalFrame Carry(in ArrivalFrame frame, float seconds, float thump)
    {
        float up = ArrivalCurves.Share(seconds, thump, thump + StraightenSeconds);
        float height = 0.9f + (0.1f * (up <= 0f ? 0f : ArrivalCurves.Overshoot(up) + (MathF.Sin(up * MathF.PI) * 0.6f)));
        float width = 1f + ((1f - height) * 0.5f);
        return frame with { Scale = frame.Scale * new Vector2(width, height), Shadow = frame.Shadow * (seconds < thump ? 0.65f : 1f) };
    }

    /// <summary>A shadow that grows from the middle of the place, and pebbles that jump.</summary>
    public static void Tell(in ArrivalSubject subject, float tell, float thump, ref ArrivalCells cells)
    {
        float grown = ArrivalCurves.EaseOut(ArrivalCurves.Share(subject.Seconds, 0f, tell));
        float alpha = 1f - ArrivalCurves.Share(subject.Seconds, thump, thump + ThumpDustSeconds);
        ColorRgba shadow = ColorRgba.MixKeepingAlpha(subject.Ground.Colour, ArrivalCurves.Darken(subject.Ground.Colour, 0.72f), 0.75f);
        ArrivalCurves.DitheredPool(subject.Radius * 2f * grown * alpha, shadow, ref cells);

        if (subject.Seconds >= tell + 0.2f)
        {
            return;
        }

        for (int i = 0; i < Pebbles; i++)
        {
            float angle = (i + CellNoise.At(subject.Seed, i, 7)) / Pebbles * MathF.Tau;
            Vector2 at = ArrivalCurves.Ring(angle, subject.Radius * (0.8f + CellNoise.At(subject.Seed, i, 8)));
            float hop = MathF.Abs(MathF.Sin((subject.Seconds * 11f) + (i * 1.7f))) * (3f + (7f * grown));
            cells.Add(at - new Vector2(0f, hop), 3.5f, ArrivalCurves.Darken(subject.Ground.Colour, 0.3f), grown * 2f, ArrivalLayer.Front);
        }
    }

    /// <summary>The ring of dust the thump raises.</summary>
    public static void Thump(in ArrivalSubject subject, float thump, ref ArrivalCells cells)
    {
        float q = ArrivalCurves.Share(subject.Seconds, thump, thump + ThumpDustSeconds);
        if (subject.Seconds < thump || q >= 1f)
        {
            return;
        }

        ColorRgba dust = subject.Ground.IsWater ? new ColorRgba(214, 238, 255, 255) : ArrivalCurves.Lighten(subject.Ground.Colour, 0.45f);
        float out01 = ArrivalCurves.EaseOut(q);
        DustClumps.Add(subject.Seed, ThumpClumps, subject.Radius * (1.2f + (2.4f * out01)), 7f * (1f - (0.5f * q)), dust, 1f - (q * q), ref cells);
    }
}
