// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Items.Definitions;

namespace Carbon.Items.Enchanting.Config;

/// <summary>One enchant (<c>enchantments.json</c> <c>enchants[]</c>).</summary>
public sealed record EnchantEntryDefinition
{
    /// <summary>Gets or sets the lower_snake code.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the numeric id stored on items (<c>1..255</c>, never reused).</summary>
    public int NumericId { get; set; }

    /// <summary>Gets or sets the budget category.</summary>
    public EnchantCategory Category { get; set; }

    /// <summary>Gets or sets the item kinds (<c>weapon</c>, <c>armor</c>, <c>accessory</c>, <c>tool</c>, <c>any</c>).</summary>
    public IReadOnlyList<string> AppliesTo { get; set; } = [];

    /// <summary>Gets or sets the equipment slots it is limited to (empty = any).</summary>
    public IReadOnlyList<EquipmentSlotKind> Slots { get; set; } = [];

    /// <summary>Gets or sets a value indicating whether only bows and staffs may roll it.</summary>
    public bool RangedOnly { get; set; }

    /// <summary>Gets or sets the hook it feeds.</summary>
    public EnchantEffect Effect { get; set; }

    /// <summary>Gets or sets the per-rank values (one per rank, so the length is the max rank).</summary>
    public IReadOnlyList<float> Values { get; set; } = [];

    /// <summary>Gets or sets the highest rank (must equal the number of values).</summary>
    public int MaxRank { get; set; }

    /// <summary>Gets or sets the budget points of one unit of value (1 for plain percent effects).</summary>
    public float BudgetScale { get; set; } = 1f;

    /// <summary>Gets or sets the roll weight.</summary>
    public int Weight { get; set; }

    /// <summary>Gets or sets the lowest item tier it may roll on.</summary>
    public int MinItemTier { get; set; } = 1;

    /// <summary>Gets or sets the enchant codes it may not share an item with.</summary>
    public IReadOnlyList<string> IncompatibleWith { get; set; } = [];

    /// <summary>Gets or sets the monster family of a bane enchant.</summary>
    public string? Family { get; set; }
}
