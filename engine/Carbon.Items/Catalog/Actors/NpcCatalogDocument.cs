// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Catalog.Actors;

/// <summary>JSON root envelope for <c>resources/config/npcs.json</c> (ADR-069).</summary>
public sealed class NpcCatalogDocument
{
    /// <summary>Schema version.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Friendly NPC archetypes.</summary>
    public List<NpcDefinitionDto> Npcs { get; set; } = [];
}
