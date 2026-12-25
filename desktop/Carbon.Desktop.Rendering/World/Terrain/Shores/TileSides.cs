// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>Which way side <c>n</c> and corner <c>n</c> of a tile lie (sides north, east, south, west; corners NW, NE, SE, SW).</summary>
internal static class TileSides
{
    /// <summary>The number of sides, and of corners.</summary>
    public const int Count = 4;

    /// <summary>Gets the step to the neighbour across a side.</summary>
    public static (int X, int Y) Offset(int side) => side switch { 0 => (0, -1), 1 => (1, 0), 2 => (0, 1), _ => (-1, 0) };

    /// <summary>Gets a corner as 0 or 1 along each axis of the tile.</summary>
    public static (int X, int Y) Corner(int corner) => (corner is 1 or 2 ? 1 : 0, corner >= 2 ? 1 : 0);
}
