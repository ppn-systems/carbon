// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.Statuses.Config;

/// <summary>Buff granted when a sleeper wakes with at least <see cref="MinRestFraction"/> rest.</summary>
public sealed class RestedOnWakeRule
{
    /// <summary>Gets the effect key.</summary>
    public string Effect { get; set; } = string.Empty;

    /// <summary>Gets the minimum rest fraction at wake-up.</summary>
    public float MinRestFraction { get; set; } = 1f;
}
