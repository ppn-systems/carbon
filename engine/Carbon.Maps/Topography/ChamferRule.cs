// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Topography;

/// <summary>
/// Which ledge tiles have a corner cut at 45 degrees: an outer corner of a ledge that goes on to the north. The drop is
/// one slanted face there, drawn by the client and walked by the collision alike.
/// </summary>
public static class ChamferRule
{
    /// <summary>
    /// Gets whether a tile of height <paramref name="own"/> is chamfered, given the heights of its four neighbours.
    /// </summary>
    /// <param name="own">The tile's height level.</param>
    /// <param name="north">The height north of it.</param>
    /// <param name="east">The height east of it.</param>
    /// <param name="south">The height south of it.</param>
    /// <param name="west">The height west of it.</param>
    /// <param name="eastCorner">Whether the south east corner is cut; otherwise the south west one.</param>
    /// <param name="lowerHeight">The height of the ground that fills the cut away triangle.</param>
    public static bool TryGet(byte own, byte north, byte east, byte south, byte west, out bool eastCorner, out byte lowerHeight)
    {
        eastCorner = east < own;
        if (south >= own || north != own || eastCorner == (west < own))
        {
            lowerHeight = 0;
            return false;
        }

        lowerHeight = Math.Max(south, eastCorner ? east : west);
        return true;
    }
}
