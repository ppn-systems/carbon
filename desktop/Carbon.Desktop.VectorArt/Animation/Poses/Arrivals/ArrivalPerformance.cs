// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.VectorArt.Compiled.Rigs;

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>
/// The arrival of one monster at one moment (ADR-134): its way's figure and squares, what a boss adds around them, and
/// what reduced motion and the Low preset leave of them. A pure function of the subject and the style.
/// </summary>
public static class ArrivalPerformance
{
    private static readonly IArrivalWay[] s_ways = [new RiseArrival(), new LeapArrival(), new GatherArrival(), new BurnArrival()];

    /// <summary>How the figure stands.</summary>
    public static ArrivalFrame Pose(ArrivalKind kind, in ArrivalSubject subject, in ArrivalStyle style)
    {
        if (subject.Seconds >= subject.Duration)
        {
            return ArrivalFrame.Standing;
        }

        if (style.ReduceMotion)
        {
            float fade = Math.Clamp(subject.Seconds / subject.Duration, 0f, 1f);
            return ArrivalFrame.Standing with { Opacity = fade, Shadow = fade };
        }

        float k = Coming(in subject);
        ArrivalFrame frame = s_ways[(int)kind].Pose(in subject, k);
        if (!subject.IsBoss)
        {
            return frame;
        }

        return subject.Seconds < ArrivalBeats.TellSeconds
            ? ArrivalFrame.Unseen
            : BossArrival.Carry(in frame, subject.Seconds, ArrivalBeats.ThumpSeconds);
    }

    /// <summary>The squares of this moment, into <paramref name="cells"/>.</summary>
    public static void Cells(ArrivalKind kind, in ArrivalSubject subject, in ArrivalStyle style, ref ArrivalCells cells)
    {
        if (subject.Seconds >= subject.Duration)
        {
            return;
        }

        IArrivalWay way = s_ways[(int)kind];
        if (style.ReduceMotion || style.Low)
        {
            Ring(way, in subject, ref cells);
            return;
        }

        if (subject.IsBoss)
        {
            BossArrival.Tell(in subject, ArrivalBeats.TellSeconds, ArrivalBeats.ThumpSeconds, ref cells);
            BossArrival.Thump(in subject, ArrivalBeats.ThumpSeconds, ref cells);
            if (subject.Seconds < ArrivalBeats.TellSeconds)
            {
                return;
            }
        }

        float k = Coming(in subject);
        if (k < 1f)
        {
            way.Cells(in subject, in style, k, ref cells);
        }
    }

    // How far the coming itself is: all of an ordinary arrival, the middle of a boss's.
    private static float Coming(in ArrivalSubject subject) => subject.IsBoss
        ? ArrivalCurves.Share(subject.Seconds, ArrivalBeats.TellSeconds, ArrivalBeats.ThumpSeconds)
        : ArrivalCurves.Share(subject.Seconds, 0f, subject.Duration);

    // A broken ring lying on the ground: all that is left of the squares.
    private static void Ring(IArrivalWay way, in ArrivalSubject subject, ref ArrivalCells cells)
    {
        int count = subject.IsBoss ? 20 : 12;
        float alpha = ArrivalCurves.Share(subject.Seconds, 0f, 0.1f) *
            (1f - ArrivalCurves.Share(subject.Seconds, subject.Duration - 0.15f, subject.Duration));
        for (int i = 0; i < count; i++)
        {
            Vector2 at = ArrivalCurves.Ring((i + 0.5f) / count * MathF.Tau, subject.Radius * 1.7f);
            cells.Add(at, subject.IsBoss ? 7f : 4.5f, 3f, way.Ring(in subject), alpha, ArrivalLayer.Ground);
        }
    }
}
