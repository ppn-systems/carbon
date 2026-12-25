// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>
/// When the client warns of low health: the red edge, the health bar and the heartbeat all start and stop by it.
/// <see cref="PeriodSeconds"/> is the heartbeat's alone; the edge and the bar beat at their own pace.
/// </summary>
public static class LowHealthWarning
{
    /// <summary>The warning starts below this share of health.</summary>
    public const float StartFraction = 0.25f;

    /// <summary>The warning stops above this share of health.</summary>
    public const float StopFraction = 0.30f;

    /// <summary>Below this share of health the beat is twice as fast.</summary>
    public const float UrgentFraction = 0.10f;

    /// <summary>Whether the warning is on, given whether it was on a frame ago.</summary>
    public static bool IsActive(bool wasActive, float health, float maxHealth, bool dead, bool inMenu)
    {
        if (dead || inMenu || maxHealth <= 0f || health <= 0f)
        {
            return false;
        }

        float fraction = health / maxHealth;
        return wasActive ? fraction <= StopFraction : fraction < StartFraction;
    }

    /// <summary>Seconds from one heartbeat to the next.</summary>
    public static float PeriodSeconds(float fraction) => fraction < UrgentFraction ? 0.5f : 1f;
}
