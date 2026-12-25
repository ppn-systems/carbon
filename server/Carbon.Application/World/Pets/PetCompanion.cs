// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Pets;

/// <summary>What the world remembers of one player's following pet, one part for each job; nothing here is saved.</summary>
internal sealed class PetCompanion
{
    /// <summary>Gets the pet's entity in the world.</summary>
    public PetBody Body { get; } = new();

    /// <summary>Gets whom the pet fights.</summary>
    public PetAim Aim { get; } = new();

    /// <summary>Gets what the pet distracts.</summary>
    public PetHold Hold { get; } = new();

    /// <summary>Gets what the owner has not been told yet.</summary>
    public PetNews News { get; } = new();
}
