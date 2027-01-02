// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Bags;

/// <summary>One bag of <c>item_bags.json</c>.</summary>
public sealed record ItemBagEntry
{
    /// <summary>Gets or sets the code of the bag.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Gets or sets how many things are drawn.</summary>
    public int Picks { get; set; }

    /// <summary>Gets or sets the gem kinds of <c>gems.json</c> the lines that name a gem level draw from.</summary>
    public IReadOnlyList<string> GemKinds { get; set; } = [];

    /// <summary>Gets or sets what the bag can hold.</summary>
    public IReadOnlyList<ItemBagLineEntry> Contents { get; set; } = [];
}
