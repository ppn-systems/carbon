// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>How the land of a tile ends above the open sky: straight, or slanted as the terrain chamfers a corner.</summary>
internal enum RimShape
{
    Straight,

    /// <summary>The line rises from the tile's lower left to its upper right: the land goes on to the west.</summary>
    SlopeEast,

    /// <summary>The line falls from the tile's upper left to its lower right: the land goes on to the east.</summary>
    SlopeWest,
}
