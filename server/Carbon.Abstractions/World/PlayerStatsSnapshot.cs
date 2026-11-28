// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;

namespace Carbon.Abstractions.World;

/// <summary>
/// Immutable per-player vitals, traits, binary progression payload, and active cooldown snapshot
/// dispatched via <see cref="IWorldOutboundSink"/>.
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
    byte[] ProgressionBlob,
    ushort[] CooldownSkillIds,
    float[] CooldownRemainingSeconds,
    PlayerNeedsSnapshot Needs = default);
