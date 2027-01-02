// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps.Travel;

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

    /// <summary>Target identifier for the underworld below the mines (ADR-227).</summary>
    public const string Underworld = "underworld";

    /// <summary>Prefix of the target that travels to one listed waystone destination; the id follows (ADR-126 D7).</summary>
    public const string WaystoneTravelPrefix = "waystone:to:";

    /// <summary>Target identifier for recalling to the player's bound Home Bed or Waystone.</summary>
    public const string WaystoneHome = "waystone:home";
}
