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
    private const int Cracks = 6;
    private const int CrackSteps = 7;
    private const int Pebbles = 8;
    private const int ThumpCells = 24;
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

    /// <summary>Cracks that run out from the place, and pebbles that jump.</summary>
    public static void Tell(in ArrivalSubject subject, float tell, float thump, ref ArrivalCells cells)
    {
        float grown = ArrivalCurves.EaseOut(ArrivalCurves.Share(subject.Seconds, 0f, tell));
        float alpha = 1f - ArrivalCurves.Share(subject.Seconds, thump, thump + ThumpDustSeconds);
        ColorRgba crack = ArrivalCurves.Darken(subject.Ground.Colour, 0.72f);
        ColorRgba lip = ArrivalCurves.Lighten(subject.Ground.Colour, 0.3f);
        for (int i = 0; i < Cracks && alpha > 0f; i++)
        {
            float angle = (i + (CellNoise.At(subject.Seed, i, 5) * 0.6f)) / Cracks * MathF.Tau;
            Vector2 along = ArrivalCurves.Ring(angle, 1f);
            Vector2 across = Vector2.Normalize(new Vector2(-along.Y, along.X));
            float reach = subject.Radius * (1.7f + (0.7f * CellNoise.At(subject.Seed, i, 6)));

            // A jagged line of squares that touch: it runs outwards and thins to its tip.
            for (int step = 0; step < CrackSteps; step++)
            {
                float share = (step + 1f) / CrackSteps;
                if (share > grown + 0.05f)
                {
                    break;
                }

                float jag = ((step & 1) == 0 ? 1f : -1f) * (1.2f + (2.4f * CellNoise.At(subject.Seed, (i * CrackSteps) + step, 7)));
                Vector2 at = (along * ((subject.Radius * 0.3f) + ((reach - (subject.Radius * 0.3f)) * share))) + (across * jag);
                float size = 4.6f - (2.4f * share);
                cells.Add(at, size + 1.4f, size, crack, alpha, ArrivalLayer.Ground);
                if (step == 1)
                {
                    cells.Add(at + new Vector2(0f, size), size, 1.8f, lip, alpha * 0.7f, ArrivalLayer.Ground);
                }
            }
        }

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
        for (int i = 0; i < ThumpCells; i++)
        {
            float angle = (i + (CellNoise.At(subject.Seed, i, 9) * 0.5f)) / ThumpCells * MathF.Tau;
            Vector2 at = ArrivalCurves.Ring(angle, subject.Radius * (1.2f + (2.4f * out01)));
            cells.Add(at, 8f * (1f - (0.5f * q)), i % 3 == 0 ? ArrivalCurves.Darken(dust, 0.25f) : dust, 1f - (q * q),
                at.Y > 0f ? ArrivalLayer.Front : ArrivalLayer.Behind);
        }
    }
}
