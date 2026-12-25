// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>How a species comes into being before somebody's eyes (<c>arrival</c> in a monster rig).</summary>
public enum ArrivalKind : byte
{
    /// <summary>Out of the ground.</summary>
    Rise = 0,

    /// <summary>In from the side turned away from the nearest player; what flies comes down from above.</summary>
    Leap = 1,

    /// <summary>Gathers from squares of its own body and fills in from below.</summary>
    Gather = 2,

    /// <summary>Stands as a dark shape in a ring of flame and takes on its colours.</summary>
    Burn = 3,
}
