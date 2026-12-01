// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Crafting;

/// <summary>
/// JSON shape of one furnace fuel in <c>recipes.json → fuels</c> (ADR-053): one unit of <see cref="Item"/> burns for
/// <see cref="Smelts"/> smelts.
/// </summary>
public sealed record FuelDefinition
{
    /// <summary>Gets the fuel item code.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Gets how many smelts one unit burns for.</summary>
    public int Smelts { get; set; }
}
