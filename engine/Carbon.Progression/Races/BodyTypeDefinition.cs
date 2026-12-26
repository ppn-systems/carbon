// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Progression.Races;

/// <summary>One body type a race allows (<c>races.json</c> <c>races[].bodies[]</c>, ADR-042).</summary>
public sealed record BodyTypeDefinition
{
    /// <summary>Gets the body type id, unique within its race. It is what characters store and the wire carries.</summary>
    public byte Id { get; init; }

    /// <summary>Gets the stable code (<c>male</c>, <c>female</c>), for logs and tools.</summary>
    [JsonInclude]
    public string Code { get; internal set; } = string.Empty;

    /// <summary>Gets the localization key of the body type's name.</summary>
    [JsonInclude]
    public string NameKey { get; internal set; } = string.Empty;

    /// <summary>Gets the rig file, relative to the art root (e.g. <c>heroes/human_male.cvg.json</c>).</summary>
    [JsonInclude]
    public string Rig { get; internal set; } = string.Empty;
}
