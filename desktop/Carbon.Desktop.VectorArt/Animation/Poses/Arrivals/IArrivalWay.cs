// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>
/// One way of arriving: a pure function of the subject's seconds, species and ground. A way knows how the figure comes and
/// which squares go with it; what every boss does before and after is <see cref="BossArrival"/>'s.
/// </summary>
internal interface IArrivalWay
{
    /// <summary>The figure, <paramref name="k"/> of the way through the coming.</summary>
    ArrivalFrame Pose(in ArrivalSubject subject, float k);

    /// <summary>The squares of this moment.</summary>
    void Cells(in ArrivalSubject subject, in ArrivalStyle style, float k, ref ArrivalCells cells);

    /// <summary>The colour of the ring on the ground that is all there is on the Low preset and with reduced motion.</summary>
    ColorRgba Ring(in ArrivalSubject subject);
}
