// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;
using Carbon.Items.Crafting;

namespace Carbon.Items.Repair;

/// <summary>One <c>families[]</c> entry: the materials a group of items is repaired with.</summary>
public sealed record RepairFamilyDefinition
{
    /// <summary>Gets the family id (for example <c>wood</c>, <c>iron</c>).</summary>
    [JsonInclude]
    public string Id { get; internal set; } = string.Empty;

    /// <summary>Gets the lowest station tier that can repair the family.</summary>
    public int StationTier { get; init; }

    /// <summary>Gets the materials of a full repair (0 → max) of a tier-100 % item.</summary>
    [JsonInclude]
    public IReadOnlyList<RecipeItemAmount> Materials { get; internal set; } = [];

    /// <summary>Gets the item codes of the family.</summary>
    [JsonInclude]
    public IReadOnlyList<string> Items { get; internal set; } = [];
}
