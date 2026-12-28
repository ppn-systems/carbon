// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Creatures.Definitions;

/// <summary>What every monster's health and damage are multiplied by at birth; the rules of a world set it (ADR-202 D3).</summary>
public sealed record MonsterToughness
{
    /// <summary>Gets the monsters as the documents have them.</summary>
    public static MonsterToughness Plain { get; } = new();

    /// <summary>Gets what health is multiplied by.</summary>
    [JsonInclude]
    public float Health { get; internal set; } = 1f;

    /// <summary>Gets what damage is multiplied by.</summary>
    [JsonInclude]
    public float Damage { get; internal set; } = 1f;
}
