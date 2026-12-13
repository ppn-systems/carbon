// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.FastTravel;

/// <summary>
/// Categorizes the destination kind selected by <see cref="WaystoneTravelService"/>.
/// </summary>
public enum WaystoneTargetKind : byte
{
    /// <summary>The player's owned home bed.</summary>
    HomeBed = 0,

    /// <summary>A player-placed waystone structure.</summary>
    PlayerWaystone = 1,

    /// <summary>The Skyhaven town plaza fallback.</summary>
    SkyhavenPlaza = 2,
}
