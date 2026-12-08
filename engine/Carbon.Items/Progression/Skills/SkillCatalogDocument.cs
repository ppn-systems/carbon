// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Progression.Skills;

/// <summary>JSON root envelope for <c>resources/config/skills.json</c> (ADR-069).</summary>
public sealed class SkillCatalogDocument
{
    /// <summary>Schema version.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Declared skill definitions.</summary>
    public List<SkillDefinitionDto> Skills { get; set; } = [];
}
