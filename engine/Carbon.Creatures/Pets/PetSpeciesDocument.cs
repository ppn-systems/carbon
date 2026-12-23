// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Pets;

/// <summary>One tameable species in <c>pets.json</c>.</summary>
public sealed record PetSpeciesDocument
{
    /// <summary>Gets the monster id of <c>monsters.json</c>.</summary>
    public string Monster { get; init; } = string.Empty;

    /// <summary>Gets the trait: fetch, warn, glow, slow, distract or prospect.</summary>
    public string Trait { get; init; } = string.Empty;
}
