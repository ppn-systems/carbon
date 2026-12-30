// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Economy.Chests;

namespace Carbon.Economy.Treasure;

/// <summary>One map in <c>treasure.json</c> and the treasure it leads to.</summary>
public sealed record TreasureMapEntry
{
    /// <summary>Gets or sets the map's item code.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Gets or sets the lowest monster stage whose sources drop this map.</summary>
    public int MinLevel { get; set; }

    /// <summary>Gets or sets the least gold.</summary>
    public long MinGold { get; set; }

    /// <summary>Gets or sets the most gold.</summary>
    public long MaxGold { get; set; }

    /// <summary>Gets or sets how many material stacks are rolled.</summary>
    public int MaterialRolls { get; set; }

    /// <summary>Gets or sets the weighted materials.</summary>
    public IReadOnlyList<TreasureLootEntry> Materials { get; set; } = [];

    /// <summary>Gets or sets the chance of one enchant scroll.</summary>
    public float ScrollChance { get; set; }

    /// <summary>Gets or sets the scroll item code.</summary>
    public string Scroll { get; set; } = string.Empty;

    /// <summary>Gets or sets the chance of the next tier's map (ignored for the last).</summary>
    public float NextMapChance { get; set; }
}
