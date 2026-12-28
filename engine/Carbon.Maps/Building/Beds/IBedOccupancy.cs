// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Beds;

/// <summary>Who already lies where, as the one asking sees it.</summary>
public interface IBedOccupancy
{
    /// <summary>Gets whether somebody other than the one asking lies in the bed.</summary>
    bool IsTaken(in BedPlace bed);
}
