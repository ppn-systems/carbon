// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Items.Crafting;

namespace Carbon.Items.Repair;

/// <summary>One <c>families[]</c> entry: the materials a group of items is repaired with.</summary>
public sealed record RepairFamilyDefinition
{
    /// <summary>Gets the family id (for example <c>wood</c>, <c>iron</c>).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Gets the lowest station tier that can repair the family.</summary>
    public int StationTier { get; init; }

    /// <summary>Gets the materials of a full repair (0 → max) of a tier-100 % item.</summary>
    public IReadOnlyList<RecipeItemAmount> Materials { get; init; } = [];

    /// <summary>Gets the item codes of the family.</summary>
    public IReadOnlyList<string> Items { get; init; } = [];
}
