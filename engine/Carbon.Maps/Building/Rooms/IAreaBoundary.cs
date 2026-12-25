// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Rooms;

/// <summary>The boundary of a flood of <see cref="RoomDetector.IsAreaClosed"/>.</summary>
public interface IAreaBoundary
{
    /// <summary>Judges the step between two neighbouring tiles.</summary>
    /// <param name="fromX">World tile X of the tile inside the area.</param>
    /// <param name="fromY">World tile Y of the tile inside the area.</param>
    /// <param name="toX">World tile X of the neighbour.</param>
    /// <param name="toY">World tile Y of the neighbour.</param>
    /// <returns>Whether the step is open, closed or a way out.</returns>
    AreaStep Judge(int fromX, int fromY, int toX, int toY);
}
