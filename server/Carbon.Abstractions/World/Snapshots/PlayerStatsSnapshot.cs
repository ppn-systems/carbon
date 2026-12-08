// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Abstractions.World.Sinks;

namespace Carbon.Abstractions.World.Snapshots;

/// <summary>
/// Immutable per-player vitals, traits, and binary progression payload
/// dispatched via <see cref="IWorldOutboundSink"/> alongside active cooldowns.
/// </summary>
public readonly record struct PlayerStatsSnapshot(
    ushort Level,
    uint Experience,
    uint XpToNextLevel,
    float CurrentHealth,
    float MaxHealth,
    float CurrentMana,
    float MaxMana,
    float CurrentStamina,
    float MaxStamina,
    float Defense,
    bool LeveledUp,
    CharacterTraits Traits,
    CharacterSkillMask UnlockedSkillMask,
    ushort UnspentStatPoints,
    ushort UnspentSkillPoints,
    ReadOnlyMemory<byte> ProgressionBlob,
    PlayerNeedsSnapshot Needs = default,
    ReadOnlyMemory<ushort> EquippedSkillIds = default);
