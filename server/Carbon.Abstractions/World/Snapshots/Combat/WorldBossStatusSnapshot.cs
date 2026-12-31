// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.WorldBosses;

namespace Carbon.Abstractions.World.Snapshots.Combat;

/// <summary>The fields of a <c>WorldBossChangedEvent</c> packet.</summary>
public readonly record struct WorldBossStatusSnapshot(
    WorldBossPhase Phase,
    ushort Species,
    float X,
    float Y,
    uint TimeLeftMs,
    ushort HealthPermille,
    ushort DamagePermille,
    ushort Hits,
    ushort NearSeconds,
    bool Qualified,
    long Gold,
    ushort Items,
    ushort NoBuildTiles);
