// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Tower;

/// <summary>Five floors of <c>tower.json</c>: their monster pool and boss.</summary>
public sealed record TowerBandEntry
{
    /// <summary>Gets or sets the monster ids a wave is drawn from.</summary>
    public IReadOnlyList<string> Monsters { get; set; } = [];

    /// <summary>Gets or sets the monster id of the boss on the band's last floor.</summary>
    public string Boss { get; set; } = string.Empty;
}
