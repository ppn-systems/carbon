// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.Contracts.Entities.Attacks;

/// <summary>
/// Boss enrage threshold shared by the server brain (faster, harder-hitting boss) and the client (its rage look).
/// Derived from replicated health, so it needs no wire field.
/// </summary>
public static class BossEnrage
{
    /// <summary>Health fraction at or below which a boss is enraged.</summary>
    public const float HealthFraction = 0.45f;

    /// <summary>Returns whether a living monster of <paramref name="rank"/> is enraged at the given health.</summary>
    /// <param name="rank">Monster rank; only <see cref="MonsterRank.Boss"/> enrages.</param>
    /// <param name="currentHealth">Current health points.</param>
    /// <param name="maxHealth">Maximum health points (0 when unknown).</param>
    /// <returns><see langword="true"/> when the boss is alive and at or below <see cref="HealthFraction"/> of its health.</returns>
    public static bool IsEnraged(MonsterRank rank, float currentHealth, float maxHealth) =>
        rank == MonsterRank.Boss && maxHealth > 0f && currentHealth > 0f && currentHealth <= maxHealth * HealthFraction;
}
