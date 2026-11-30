// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Progression;

/// <summary>
/// Root JSON document for <c>resources/config/skills.json</c> (ADR-014, ADR-048).
/// </summary>
public sealed class SkillCatalogDocument
{
    /// <summary>Gets or initializes the schema version.</summary>
    public int SchemaVersion { get; init; } = SkillRules.CurrentSchemaVersion;

    /// <summary>Gets or initializes the ordered list of race-gated skill definitions.</summary>
    public List<SkillDefinition> Skills { get; init; } = [];
}
