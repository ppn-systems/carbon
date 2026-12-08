// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Enchanting.Config;

/// <summary>One Enchanting Scroll grade (<c>enchantments.json</c> <c>ranks[]</c>).</summary>
public sealed record EnchantScrollDefinition
{
    /// <summary>Gets or sets the scroll item code.</summary>
    public string Scroll { get; set; } = string.Empty;

    /// <summary>Gets or sets the grade.</summary>
    public ScrollGrade Grade { get; set; }

    /// <summary>Gets or sets the highest item tier it works on (<c>0</c> = any).</summary>
    public int MaxItemTier { get; set; }

    /// <summary>Gets or sets the roll weights of ranks I..V.</summary>
    public IReadOnlyList<int> Weights { get; set; } = [];
}
