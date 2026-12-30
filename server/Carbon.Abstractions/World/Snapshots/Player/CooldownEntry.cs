// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Snapshots.Player;

/// <summary>
/// Single active skill cooldown entry included in a <see cref="PlayerStatsSnapshot"/> sync.
/// </summary>
public readonly record struct CooldownEntry(ushort SkillId, float RemainingSeconds);
