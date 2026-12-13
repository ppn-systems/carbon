// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps;

/// <summary>
/// Canonical portal target identifiers sent in portal interaction packets and
/// matched by server-side world-transfer handlers.
/// </summary>
public static class WorldPortalTargets
{
    /// <summary>Target identifier for the primary Overworld surface.</summary>
    public const string Overworld = "overworld";

    /// <summary>Target identifier for the Skyhaven sanctuary hub.</summary>
    public const string Skyhaven = "skyhaven";

    /// <summary>Target identifier for the subterranean Cavern dungeon world.</summary>
    public const string Caverns = "caverns";

    /// <summary>Target identifier for cycling to the next unlocked Waystone.</summary>
    public const string WaystoneNext = "waystone:next";

    /// <summary>Target identifier for recalling to the player's bound Home Bed or Waystone.</summary>
    public const string WaystoneHome = "waystone:home";
}
