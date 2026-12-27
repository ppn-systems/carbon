// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Pets;

/// <summary>What a <c>PetCommand</c> asks for (ADR-104 D7).</summary>
public enum PetAction : byte
{
    /// <summary>Make the pet of a stable slot follow.</summary>
    Summon = 1,

    /// <summary>Put the following pet away.</summary>
    Dismiss = 2,

    /// <summary>Feed the pet of a stable slot one food item from a bag slot.</summary>
    Feed = 3,

    /// <summary>Release the pet of a stable slot for good.</summary>
    Release = 4,
}
