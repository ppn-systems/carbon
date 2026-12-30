// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Pets;

namespace Carbon.Abstractions.World.Snapshots.Entities;

/// <summary>One pet of a <see cref="PetStatusSnapshot"/>.</summary>
public readonly record struct PetSlotSnapshot(
    ushort Species,
    PetTrait Trait,
    byte Level,
    uint Experience,
    uint ExperienceToNext,
    byte Fullness,
    byte Health,
    uint KnockedOutMs);
