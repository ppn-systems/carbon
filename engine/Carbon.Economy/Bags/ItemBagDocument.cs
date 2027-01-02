// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Bags;

/// <summary>Root of <c>item_bags.json</c> (server-only, ADR-230 D2).</summary>
public sealed record ItemBagDocument
{
    /// <summary>Gets or sets the schema version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the bags.</summary>
    public IReadOnlyList<ItemBagEntry> Bags { get; set; } = [];
}
