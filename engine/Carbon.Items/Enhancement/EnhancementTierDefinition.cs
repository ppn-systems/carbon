// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Items.Enhancement;

/// <summary>
/// One <c>tiers[]</c> entry of <c>enhancement.json</c> (ADR-024): what forging an item of <see cref="Tier"/> costs on top
/// of the per-level row. The gold fee is the row's gold times <see cref="GoldMultiplier"/>; each attempt also spends the
/// row's <c>ingots</c> of <see cref="Ingot"/> and its <c>catalysts</c> of <see cref="Catalyst"/>.
/// </summary>
public sealed record EnhancementTierDefinition
{
    /// <summary>Gets the item tier this entry applies to (<c>1..</c>, contiguous).</summary>
    public int Tier { get; init; }

    /// <summary>Gets the gold multiplier applied to every level's gold fee.</summary>
    [JsonInclude]
    public int GoldMultiplier { get; internal set; } = 1;

    /// <summary>Gets the item code of the tier's metal ingot (smelting, ADR-053).</summary>
    [JsonInclude]
    public string Ingot { get; internal set; } = string.Empty;

    /// <summary>Gets the item code of the tier's rare catalyst drop (the top levels only).</summary>
    [JsonInclude]
    public string Catalyst { get; internal set; } = string.Empty;
}
