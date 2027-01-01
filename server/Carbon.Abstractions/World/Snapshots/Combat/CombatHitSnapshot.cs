// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Snapshots.Combat;

/// <summary>One hit, or heal, as the players around are told of it.</summary>
/// <param name="AttackerNetworkId">Who dealt it; 0 for the world itself.</param>
/// <param name="DefenderNetworkId">Who took it.</param>
/// <param name="Damage">Health taken; a heal is negative.</param>
/// <param name="RemainingHealth">The defender's health after it.</param>
/// <param name="IsCritical">Whether it was a critical hit.</param>
/// <param name="IsKilled">Whether it killed the defender.</param>
/// <param name="StatusEffectId">The status effect whose pulse it is (ADR-029 D9); 0 for a direct hit.</param>
/// <param name="StatusEffectLevel">That effect's level (ADR-036); 0 for a direct hit.</param>
public readonly record struct CombatHitSnapshot(
    ulong AttackerNetworkId,
    ulong DefenderNetworkId,
    float Damage,
    float RemainingHealth,
    bool IsCritical,
    bool IsKilled,
    ushort StatusEffectId = 0,
    byte StatusEffectLevel = 0);
