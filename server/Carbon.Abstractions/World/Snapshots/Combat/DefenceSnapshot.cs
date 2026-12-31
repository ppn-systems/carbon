// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Defence;

namespace Carbon.Abstractions.World.Snapshots.Combat;

/// <summary>What one <c>DefenceChangedEvent</c> packet carries (ADR-096 D8).</summary>
public readonly record struct DefenceSnapshot(
    DefencePhase Phase,
    int PostTileX,
    int PostTileY,
    byte Wave,
    byte WaveCount,
    ushort MonstersLeft,
    float PostDurability,
    ushort Seconds);
