// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Enchanting.Config;

/// <summary>The line-editing scrolls (<c>enchantments.json</c> <c>services</c>).</summary>
public sealed record EnchantServiceScrollsDefinition
{
    /// <summary>Gets or sets the Cleansing Scroll item code (removes one chosen line).</summary>
    public string CleansingScroll { get; set; } = string.Empty;

    /// <summary>Gets or sets the Reroll Scroll item code (re-rolls one chosen line's rank).</summary>
    public string RerollScroll { get; set; } = string.Empty;

    /// <summary>Gets or sets the rank weights I..V of a reroll.</summary>
    public IReadOnlyList<int> RerollWeights { get; set; } = [];
}
