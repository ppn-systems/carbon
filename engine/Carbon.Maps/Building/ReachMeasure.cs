// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building;

/// <summary>How the distance of a <see cref="ThingReach"/> is measured.</summary>
public enum ReachMeasure : byte
{
    /// <summary>In a straight line from the player's position to the middle of the thing's tile.</summary>
    ToTileCentre = 0,

    /// <summary>In whole tiles on either axis from the tile under the player.</summary>
    TileSquare = 1,
}
