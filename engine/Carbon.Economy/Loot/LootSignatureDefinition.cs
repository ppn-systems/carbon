// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Loot;

/// <summary>JSON shape of a boss table's signature piece: one item with its own chance, outside the weighted rolls.</summary>
public sealed record LootSignatureDefinition
{
    /// <summary>Gets the item code.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Gets the chance per kill in parts-per-million.</summary>
    public int ChancePpm { get; set; }
}
