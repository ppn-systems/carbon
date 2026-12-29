// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Treasure;

/// <summary>One weighted item of a treasure or of a chest.</summary>
public sealed record TreasureLootEntry
{
    /// <summary>Gets or sets the item code.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Gets or sets the roll weight.</summary>
    public int Weight { get; set; }

    /// <summary>Gets or sets the least quantity.</summary>
    public int Min { get; set; }

    /// <summary>Gets or sets the most quantity.</summary>
    public int Max { get; set; }
}
