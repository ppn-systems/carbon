// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Treasure;

/// <summary>What a great rock may hold in one band of strength, as <c>treasure.json</c> writes it (ADR-228 D3).</summary>
public sealed record GreatRockBandEntry
{
    /// <summary>Gets or sets the lowest zone tier the band serves.</summary>
    public int MinTier { get; set; }

    /// <summary>Gets or sets the band's most common ore, which a rock gives when no monster can come out of it.</summary>
    public GreatRockContentEntry Fallback { get; set; } = new();

    /// <summary>Gets or sets the things one of which a rock holds.</summary>
    public IReadOnlyList<GreatRockContentEntry> Contents { get; set; } = [];
}
