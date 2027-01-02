// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Treasure;

/// <summary>One thing a great rock may hold: items, a monster, or with neither nothing more than its stone.</summary>
public sealed record GreatRockContentEntry
{
    /// <summary>Gets or sets its share of the band's rocks against the other entries.</summary>
    public int Weight { get; set; }

    /// <summary>Gets or sets the item code; empty for no item.</summary>
    public string? Item { get; set; }

    /// <summary>Gets or sets how many of the item.</summary>
    public int Quantity { get; set; }

    /// <summary>Gets or sets whether a monster comes out.</summary>
    public bool Monster { get; set; }
}
