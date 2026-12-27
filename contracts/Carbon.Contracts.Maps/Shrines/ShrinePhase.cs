// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps.Shrines;

/// <summary>Where a prayer stands (ADR-126 D10).</summary>
public enum ShrinePhase : byte
{
    /// <summary>No prayer changed; the packet only lists the shrines used today.</summary>
    Snapshot = 0,

    /// <summary>A prayer began.</summary>
    Praying = 1,

    /// <summary>A prayer ended with a blessing.</summary>
    Blessed = 2,

    /// <summary>Movement or damage broke the prayer.</summary>
    Interrupted = 3,
}
