// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors.Poses;

/// <summary>
/// What a figure that is not all there yet shows of itself: under the ground it is not seen, one that fills in shows from
/// the feet up, and one that burns in stands dark before it takes its colours.
/// </summary>
internal static class ArrivalVeil
{
    // How far a figure reaches over its drawn height and under its feet.
    private const float OverHead = 1.3f;
    private const float UnderFoot = 4f;

    private static readonly ColorRgba s_silhouette = new(18, 22, 40, 255);

    /// <summary>Veils what was drawn since <paramref name="mark"/> (from <see cref="GeometryBatch.BeginVeil"/>).</summary>
    /// <param name="batch">The batch the figure was drawn into.</param>
    /// <param name="mark">The mark taken before the figure.</param>
    /// <param name="frame">How the figure stands.</param>
    /// <param name="footY">The height of the ground under it.</param>
    /// <param name="height">Its drawn height.</param>
    public static void End(GeometryBatch batch, int mark, in ArrivalFrame frame, float footY, float height)
    {
        float ground = footY + UnderFoot;
        batch.EndVeil(
            mark,
            frame.Reveal < 1f ? ground - (((height * OverHead) + UnderFoot) * frame.Reveal) : float.NegativeInfinity,
            frame.Sink > 0f ? ground : float.PositiveInfinity,
            s_silhouette,
            frame.Shade);
    }
}
