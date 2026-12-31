// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Lifecycle;

/// <summary>
/// Immutable zero-allocation value-type payload describing a domain world lifecycle event (ADR-069).
/// </summary>
public readonly record struct WorldLifecycleEvent(
    WorldLifecycleEventKind Kind,
    string WorldId,
    bool IsNight,
    bool IsBloodMoon,
    ulong PlayerConnectionId = 0UL,
    string PlayerName = "",
    int PlayerLevel = 0,
    string MonsterId = "");
