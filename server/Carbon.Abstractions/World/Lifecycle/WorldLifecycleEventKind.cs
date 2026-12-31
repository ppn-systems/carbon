// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Lifecycle;

/// <summary>
/// Domain lifecycle events emitted by an authoritative world (ADR-069).
/// </summary>
public enum WorldLifecycleEventKind : byte
{
    /// <summary>Raised once when the world finishes initialization.</summary>
    WorldStarted = 0,

    /// <summary>Raised when a player enters a world.</summary>
    PlayerJoined = 1,

    /// <summary>Raised when a player slays a monster.</summary>
    MonsterKilled = 2,

    /// <summary>Raised on the simulation tick transitioning from daytime to nightfall.</summary>
    NightStarted = 3,

    /// <summary>Raised on the simulation tick when a Blood Moon becomes active.</summary>
    BloodMoonStarted = 4,
}
