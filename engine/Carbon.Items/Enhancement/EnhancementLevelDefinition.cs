// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;
using Carbon.Items.Crafting;

namespace Carbon.Items.Enhancement;

/// <summary>One <c>levels[]</c> row: the attempt from <see cref="From"/> to <c>From + 1</c>.</summary>
public sealed record EnhancementLevelDefinition
{
    /// <summary>Gets the current level this row applies to.</summary>
    public int From { get; init; }

    /// <summary>Gets the success weight, per mille.</summary>
    public int Success { get; init; }

    /// <summary>Gets the no-change weight, per mille.</summary>
    public int NoChange { get; init; }

    /// <summary>Gets the downgrade weight, per mille.</summary>
    public int Downgrade { get; init; }

    /// <summary>Gets the destroy weight, per mille.</summary>
    public int Destroy { get; init; }

    /// <summary>Gets the gold fee of a tier-1 item (times the tier's <c>goldMultiplier</c>).</summary>
    public long Gold { get; init; }

    /// <summary>Gets how many of the item tier's ingots every attempt spends.</summary>
    public int Ingots { get; init; }

    /// <summary>Gets how many of the item tier's catalysts every attempt spends (0 below the top levels).</summary>
    public int Catalysts { get; init; }

    /// <summary>Gets the tier-independent materials spent on every attempt.</summary>
    [JsonInclude]
    public IReadOnlyList<RecipeItemAmount> Materials { get; internal set; } = [];
}
