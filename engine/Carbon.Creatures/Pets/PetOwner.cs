// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Pets;

/// <summary>What the owner of a pet is doing, as far as it decides whether the pet is put away (ADR-104 D6).</summary>
/// <param name="IsDead">The owner is dead.</param>
/// <param name="IsInBout">The owner fights another player.</param>
/// <param name="IsInArena">The owner is in a place that pets do not enter.</param>
/// <param name="IsSwimming">The owner is in the water.</param>
/// <param name="IsAboard">The owner is on a boat.</param>
/// <param name="IsRiding">The owner rides a mount.</param>
public readonly record struct PetOwner(bool IsDead, bool IsInBout, bool IsInArena, bool IsSwimming, bool IsAboard, bool IsRiding)
{
    /// <summary>Gets whether the pet is put away for now.</summary>
    public bool HidesPet => this.IsDead || this.IsInBout || this.IsInArena || this.IsSwimming || this.IsAboard || this.IsRiding;
}
