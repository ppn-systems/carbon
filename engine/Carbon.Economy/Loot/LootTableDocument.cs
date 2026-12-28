// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Loot;

/// <summary>
/// Root JSON document of <c>resources/config/loot.json</c>.
/// </summary>
public sealed record LootTableDocument
{
    /// <summary>Gets the schema version.</summary>
    public int Version { get; set; }

    /// <summary>Gets the share of the rare entries, in percent of the share their weights give (ADR-202 D3).</summary>
    public int RareSharePercent { get; set; } = 100;

    /// <summary>Gets every loot table.</summary>
    public IReadOnlyList<LootTableDefinition> Tables { get; set; } = [];
}
