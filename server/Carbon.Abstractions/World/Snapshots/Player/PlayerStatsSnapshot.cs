// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Sinks;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Skills;

namespace Carbon.Abstractions.World.Snapshots.Player;

/// <summary>
/// Immutable per-player vitals, traits, and binary progression payload
/// dispatched via <see cref="IPlayerStateSink"/> alongside active cooldowns.
/// </summary>
public readonly record struct PlayerStatsSnapshot(
    ulong Power,
    ulong Potential,
    float CurrentHealth,
    float MaxHealth,
    float CurrentMana,
    float MaxMana,
    float CurrentStamina,
    float MaxStamina,
    float Defense,
    CharacterTraits Traits,
    CharacterSkillMask UnlockedSkillMask,
    ReadOnlyMemory<byte> ProgressionBlob,
    PlayerNeedsSnapshot Needs = default,
    ReadOnlyMemory<ushort> EquippedSkillIds = default,
    ushort TrainingSkillId = 0,
    byte TrainingTargetRank = 0,
    long TrainingFinishUtcMs = 0L);
