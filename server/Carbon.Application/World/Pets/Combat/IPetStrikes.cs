// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Pets.Combat;

/// <summary>
/// The door a pet's bite goes through to hurt a monster: its owner's hit. Combat tells the pets of every blow, so the pets
/// cannot name combat. Call under the world lock.
/// </summary>
internal interface IPetStrikes
{
    /// <summary>Applies a hit of the owner to the targets.</summary>
    /// <returns>Whether any target was damaged.</returns>
    bool ApplyMonsterHits(PlayerState attacker, ReadOnlySpan<Entity> targets, in PlayerBlow blow);
}
