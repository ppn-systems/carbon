// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>
/// How an edge ends at its two corners.
/// </summary>
/// <param name="RoundFrom">+1 where the land turns a corner that is not cut, -1 where the water does, else 0.</param>
/// <param name="RoundTo">The same at the other end.</param>
/// <param name="FloorFrom">The least line there: 0 near deep water, so nobody wades on drawn land, else -3.</param>
/// <param name="FloorTo">The same at the other end.</param>
internal readonly record struct ShoreCorners(int RoundFrom, int RoundTo, int FloorFrom, int FloorTo)
{
    /// <summary>A corner that is neither rounded nor near deep water.</summary>
    public static ShoreCorners Plain { get; } = new(0, 0, -ShoreLine.Bound, -ShoreLine.Bound);
}
