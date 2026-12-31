// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Pets;

namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>One pet of the stable as the client last heard of it (ADR-104).</summary>
/// <param name="Species">The monster archetype it was tamed from.</param>
/// <param name="Trait">Its trait.</param>
/// <param name="Level">Its level.</param>
/// <param name="Experience">Experience toward the next level.</param>
/// <param name="ExperienceToNext">Experience the next level needs; 0 at the top.</param>
/// <param name="Fullness">Fullness, 0 to 100.</param>
/// <param name="Health">Health, 0 to 100.</param>
/// <param name="KnockedOutUntil">When a knocked out pet returns; <see langword="null"/> when well.</param>
public readonly record struct PetSlotView(
    ushort Species,
    PetTrait Trait,
    int Level,
    uint Experience,
    uint ExperienceToNext,
    int Fullness,
    int Health,
    DateTimeOffset? KnockedOutUntil)
{
    /// <summary>Gets whether the pet has nothing left to eat: it follows but does not fight.</summary>
    public bool IsHungry => this.Fullness <= 0;
}
