// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Building.Structures;

/// <summary>
/// Bitmask flags representing 4-cardinal connections to adjacent walls or doors.
/// </summary>
[Flags]
public enum WallConnectivityMask : byte
{
    /// <summary>
    /// Isolated structure with no adjacent wall or door.
    /// </summary>
    None = 0,

    /// <summary>
    /// Connected to North neighbor (Y - 1).
    /// </summary>
    North = 1 << 0, // 1

    /// <summary>
    /// Connected to East neighbor (X + 1).
    /// </summary>
    East = 1 << 1, // 2

    /// <summary>
    /// Connected to South neighbor (Y + 1).
    /// </summary>
    South = 1 << 2, // 4

    /// <summary>
    /// Connected to West neighbor (X - 1).
    /// </summary>
    West = 1 << 3 // 8
}
