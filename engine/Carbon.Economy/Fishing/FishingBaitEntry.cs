// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Fishing;

/// <summary>One bait inside <c>fishing.json</c> (ADR-209).</summary>
public sealed record FishingBaitEntry
{
    /// <summary>Gets or sets the bait's item code.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Gets or sets what the wait for a bite is multiplied by.</summary>
    public float WaitMultiplier { get; set; } = 1f;

    /// <summary>Gets or sets what the weight of a rare fish (rarity rare or above) is multiplied by.</summary>
    public float RareBoost { get; set; } = 1f;

    /// <summary>Gets or sets what the share of the track the zone covers grows by.</summary>
    public float ZoneBonus { get; set; }

    /// <summary>Gets or sets what the rod's shares of small, common, large and giant fish are multiplied by; empty for none.</summary>
    public IReadOnlyList<float> SizeBoost { get; set; } = [];
}
