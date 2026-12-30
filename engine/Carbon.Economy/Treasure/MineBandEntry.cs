// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Economy.Chests;

namespace Carbon.Economy.Treasure;

/// <summary>The loot of the chests of the mines in one band of strength, as <c>treasure.json</c> writes it (ADR-194 D5).</summary>
public sealed record MineBandEntry
{
    /// <summary>Gets or sets the lowest zone tier the band serves.</summary>
    public int MinTier { get; set; }

    /// <summary>Gets or sets the least distance from the origin of the mine, in tiles.</summary>
    public int MinTiles { get; set; }

    /// <summary>Gets or sets what a crypt chest rolls from.</summary>
    public IReadOnlyList<TreasureLootEntry> Crypt { get; set; } = [];

    /// <summary>Gets or sets what a miner's cache rolls from.</summary>
    public IReadOnlyList<TreasureLootEntry> Cache { get; set; } = [];
}
