// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Creatures.Definitions;

/// <summary>
/// Root JSON document of <c>resources/config/monsters.json</c>.
/// </summary>
public sealed class MonsterCatalogDocument
{
    /// <summary>Gets the schema version.</summary>
    [JsonInclude]
    public int SchemaVersion { get; internal set; } = 1;

    /// <summary>Gets the monster definitions.</summary>
    [JsonInclude]
    public IReadOnlyList<MonsterDefinition> Monsters { get; internal set; } = [];

    /// <summary>Gets what every monster's health and damage are multiplied by; plain when the document says nothing.</summary>
    [JsonInclude]
    public MonsterToughness Toughness { get; internal set; } = MonsterToughness.Plain;
}
