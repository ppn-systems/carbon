// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Economy.WorldBoss;

/// <summary>A boss that can appear and its own material.</summary>
public sealed class WorldBossSpecies
{
    /// <summary>Monster id in <c>monsters.json</c>.</summary>
    [JsonInclude]
    public string Monster { get; internal set; } = string.Empty;

    /// <summary>Item code of its material.</summary>
    [JsonInclude]
    public string Material { get; internal set; } = string.Empty;

    /// <summary>Item code of its signature piece.</summary>
    [JsonInclude]
    public string Signature { get; internal set; } = string.Empty;
}
