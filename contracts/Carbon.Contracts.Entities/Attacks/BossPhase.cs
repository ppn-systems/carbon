// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.Contracts.Entities.Attacks;

/// <summary>
/// Presentation phase of a boss, derived from replicated health (no wire field). The client changes the boss's look and
/// health bar per phase; the phase boundaries are visual only and do not mirror each boss's own server phase script.
/// </summary>
public static class BossPhase
{
    /// <summary>Health fraction at or below which a boss enters its second visual phase.</summary>
    public const float SecondPhaseFraction = 0.70f;

    /// <summary>Resolves the visual phase: 0 for non-bosses or unknown health, 1 above 70%, 2 down to the enrage threshold, 3 when enraged.</summary>
    /// <param name="rank">Monster rank; only <see cref="MonsterRank.Boss"/> has phases.</param>
    /// <param name="currentHealth">Current health points.</param>
    /// <param name="maxHealth">Maximum health points (0 when unknown).</param>
    /// <returns>The phase number, 0 to 3.</returns>
    public static int Resolve(MonsterRank rank, float currentHealth, float maxHealth)
    {
        if (rank != MonsterRank.Boss || maxHealth <= 0f || currentHealth <= 0f)
        {
            return 0;
        }

        float fraction = currentHealth / maxHealth;
        if (fraction <= BossEnrage.HealthFraction)
        {
            return 3;
        }

        return fraction <= SecondPhaseFraction ? 2 : 1;
    }
}
