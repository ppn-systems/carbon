// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Catalog;

/// <summary>
/// Root JSON document for <c>resources/config/npcs.json</c> (ADR-014).
/// </summary>
public sealed class NpcCatalogDocument
{
    /// <summary>Gets or initializes the schema version.</summary>
    public int SchemaVersion { get; init; } = NpcRules.CurrentSchemaVersion;

    /// <summary>Gets or initializes the town NPC archetype specifications.</summary>
    public List<NpcArchetypeSpec> Npcs { get; init; } = [];
}
