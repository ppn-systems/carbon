// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Tower;

/// <summary>One line of a chest table in <c>tower.json</c>: either an item or a gem of a level.</summary>
public sealed record TowerLootEntry
{
    /// <summary>Gets or sets the item code, or empty for a gem.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Gets or sets the level of a gem out of the height's set, or 0 for an item.</summary>
    public int Gem { get; set; }

    /// <summary>Gets or sets the smallest stack.</summary>
    public int Min { get; set; } = 1;

    /// <summary>Gets or sets the largest stack.</summary>
    public int Max { get; set; } = 1;

    /// <summary>Gets or sets the weight of the line.</summary>
    public int Weight { get; set; }
}
