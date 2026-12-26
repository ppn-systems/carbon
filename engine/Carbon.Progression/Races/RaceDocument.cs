// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Progression.Races;

/// <summary>JSON shape of <c>resources/config/races.json</c> (ADR-042). Judged and compiled by <see cref="RaceCompiler"/>.</summary>
public sealed record RaceDocument
{
    /// <summary>Gets the schema version (must be <see cref="RaceCompiler.CurrentSchemaVersion"/>).</summary>
    public int SchemaVersion { get; init; }

    /// <summary>Gets the races in creator order; the first is the creator's default.</summary>
    [JsonInclude]
    public IReadOnlyList<RaceDefinition> Races { get; internal set; } = [];
}
