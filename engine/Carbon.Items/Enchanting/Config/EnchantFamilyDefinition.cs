// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Enchanting.Config;

/// <summary>A monster family the bane enchants name (<c>enchantments.json</c> <c>families[]</c>).</summary>
public sealed record EnchantFamilyDefinition
{
    /// <summary>Gets or sets the family id (<c>beast</c>, <c>undead</c>, <c>elemental</c>).</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the <c>monsters.json</c> ids in it.</summary>
    public IReadOnlyList<string> Monsters { get; set; } = [];
}
