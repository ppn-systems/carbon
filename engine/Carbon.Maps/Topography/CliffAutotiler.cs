// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Topography;

/// <summary>
/// Stateless domain service for detecting vertical cliff face drops and plateau autotiling across discrete height
/// levels. Zero heap allocations.
/// </summary>
public static class CliffAutotiler
{
    /// <summary>
    /// Computes the cardinal cliff drop mask for an elevated tile given the pre-sampled discrete height levels of the tile
    /// and its four cardinal neighbors. Zero heap allocations.
    /// </summary>
    public static CliffFaceMask ComputeCliffMask(byte currentHeight, byte northHeight, byte eastHeight, byte southHeight, byte westHeight)
    {
        if (currentHeight == 0)
        {
            return CliffFaceMask.None; // Lowlands have no downward cliffs
        }

        CliffFaceMask mask = CliffFaceMask.None;

        if (northHeight < currentHeight)
        {
            mask |= CliffFaceMask.North;
        }

        if (eastHeight < currentHeight)
        {
            mask |= CliffFaceMask.East;
        }

        if (southHeight < currentHeight)
        {
            mask |= CliffFaceMask.South;
        }

        if (westHeight < currentHeight)
        {
            mask |= CliffFaceMask.West;
        }

        return mask;
    }
}
