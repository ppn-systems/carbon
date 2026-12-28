// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Players;

/// <summary>
/// The developer overrides of the screenshot review tool for characters who enter: set from the host's configuration
/// (Debug builds only), never from a packet. Read and written under the world lock.
/// </summary>
internal sealed class DebugArrival
{
    /// <summary>Gets or sets where every character enters while the override is on.</summary>
    public Vector2? SpawnPosition { get; set; }

    /// <summary>Gets or sets the minimum level of entering characters (CARBON_DEBUG_START_LEVEL).</summary>
    public ushort StartLevel { get; set; }

    /// <summary>Gets or sets the effects of entering characters (CARBON_DEBUG_STATUS_EFFECTS).</summary>
    public string StatusEffects { get; set; } = string.Empty;

    /// <summary>Gets or sets the hour the world starts at (CARBON_DEBUG_START_HOUR), which a kept clock does not undo.</summary>
    public float? StartHour { get; set; }
}
