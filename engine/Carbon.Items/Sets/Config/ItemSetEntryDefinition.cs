// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Sets.Config;

/// <summary>One set (<c>item_sets.json</c> <c>sets[]</c>).</summary>
public sealed class ItemSetEntryDefinition
{
    /// <summary>Gets or sets the lower_snake id.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the fallback display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the member item codes.</summary>
    public IReadOnlyList<string> Members { get; set; } = [];

    /// <summary>Gets or sets the bonuses.</summary>
    public IReadOnlyList<ItemSetBonusDefinition> Bonuses { get; set; } = [];
}
