// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Sets.Config;

/// <summary>JSON shape of <c>resources/config/item_sets.json</c> (ADR-087). Compiled by <see cref="ItemSetCatalog"/>.</summary>
public sealed class ItemSetDocument
{
    /// <summary>Gets or sets the document version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the sets.</summary>
    public IReadOnlyList<ItemSetEntryDefinition> Sets { get; set; } = [];
}
