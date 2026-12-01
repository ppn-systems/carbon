// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Items.Crafting;

namespace Carbon.Items.Enhancement;

/// <summary>One <c>levels[]</c> row: the attempt from <see cref="From"/> to <c>From + 1</c>.</summary>
public sealed record EnhancementLevelDefinition
{
    /// <summary>Gets or sets the current level this row applies to.</summary>
    public int From { get; set; }

    /// <summary>Gets or sets the success weight, per mille.</summary>
    public int Success { get; set; }

    /// <summary>Gets or sets the no-change weight, per mille.</summary>
    public int NoChange { get; set; }

    /// <summary>Gets or sets the downgrade weight, per mille.</summary>
    public int Downgrade { get; set; }

    /// <summary>Gets or sets the destroy weight, per mille.</summary>
    public int Destroy { get; set; }

    /// <summary>Gets or sets the gold fee of a tier-1 item (times the tier's <c>goldMultiplier</c>).</summary>
    public long Gold { get; set; }

    /// <summary>Gets or sets how many of the item tier's ingots every attempt spends.</summary>
    public int Ingots { get; set; }

    /// <summary>Gets or sets how many of the item tier's catalysts every attempt spends (0 below the top levels).</summary>
    public int Catalysts { get; set; }

    /// <summary>Gets or sets the tier-independent materials spent on every attempt.</summary>
    public IReadOnlyList<RecipeItemAmount> Materials { get; set; } = [];
}
