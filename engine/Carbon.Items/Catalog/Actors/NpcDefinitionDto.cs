// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Catalog.Actors;

/// <summary>JSON DTO for one NPC archetype in <c>npcs.json</c>.</summary>
public sealed class NpcDefinitionDto
{
    /// <summary>Unique NPC archetype ID.</summary>
    public ushort ArchetypeId { get; set; }

    /// <summary>Stable string key for mod overlays/localization.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>NPC display level.</summary>
    public int Level { get; set; } = 1;

    /// <summary>Collider radius in world units.</summary>
    public float Radius { get; set; } = 8.0f;

    /// <summary>Service capability names (<c>TownGuard</c>, <c>ForgeArtisan</c>, <c>Shrine</c>, <c>Trader</c>).</summary>
    public List<string> Capabilities { get; set; } = [];
}
