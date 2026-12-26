// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Creatures.Pets;

/// <summary>One tameable species in <c>pets.json</c>.</summary>
public sealed record PetSpeciesDocument
{
    /// <summary>Gets the monster id of <c>monsters.json</c>.</summary>
    [JsonInclude]
    public string Monster { get; internal set; } = string.Empty;

    /// <summary>Gets the trait: fetch, warn, glow, slow, distract or prospect.</summary>
    [JsonInclude]
    public string Trait { get; internal set; } = string.Empty;
}
