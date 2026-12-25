// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Rooms;

/// <summary>What a step from a tile to its neighbour is to a flood of <see cref="RoomDetector.IsAreaClosed"/>.</summary>
public enum AreaStep
{
    /// <summary>The neighbour belongs to the area.</summary>
    Open,

    /// <summary>The step cannot be taken.</summary>
    Closed,

    /// <summary>The step leaves the area for good, so it is not closed.</summary>
    WayOut,
}
