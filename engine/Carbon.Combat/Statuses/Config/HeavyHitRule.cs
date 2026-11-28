// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.Statuses.Config;

/// <summary>Effect applied when one hit deals at least <see cref="MinDamageFraction"/> of the victim's max HP.</summary>
public sealed class HeavyHitRule
{
    /// <summary>Gets the effect key.</summary>
    public string Effect { get; set; } = string.Empty;

    /// <summary>Gets the minimum mitigated damage as a fraction of max HP.</summary>
    public float MinDamageFraction { get; set; } = 1f;
}
