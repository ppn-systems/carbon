// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Pets;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Players.Steps;
using Carbon.Contracts.Entities.Pets;
using Carbon.Creatures.Pets;
using Carbon.Maps.Hydrology;

namespace Carbon.Application.World.Pets;

/// <summary>
/// Keeps the pets where their owner's state puts them (ADR-104 D5, D6): every one of the stable back from being knocked
/// out when its wait is over, and the chosen one put away while the owner rides, swims, duels or is dead, and out in the
/// world otherwise. Call under the world lock.
/// </summary>
internal sealed class PetKeeper
{
    private readonly PetSpawner _spawner;
    private readonly PlayerVehicles _vehicles;
    private readonly ICharacterChanges _changes;
    private readonly TimeProvider _time;
    private readonly bool _isArenaWorld;

    public PetKeeper(PetSpawner spawner, PlayerVehicles vehicles, ICharacterChanges changes, TimeProvider time, bool isArenaWorld)
    {
        _spawner = spawner;
        _vehicles = vehicles;
        _changes = changes;
        _time = time;
        _isArenaWorld = isArenaWorld;
    }

    /// <summary>Settles the pet of <paramref name="owner"/> for this tick.</summary>
    /// <returns>Whether it is out and following.</returns>
    public bool SettleLocked(PlayerState owner, PetRules rules, PetRecord? pet)
    {
        PetCompanion companion = owner.Companion;
        PetPresence presence = PetPresence.None;
        if (owner.Pets.TryRecoverDue(_time.GetUtcNow().ToUnixTimeMilliseconds()))
        {
            companion.News.Tell(PetResult.Recovered);
            _changes.MarkDirty(owner, inventoryChanged: false);
        }

        if (pet is not null)
        {
            presence = pet.PresenceWith(this.Owner(owner));
        }

        companion.News.Become(presence);
        if (companion.Body.IsOut && (presence != PetPresence.Following || !companion.Body.Shows(pet)))
        {
            _spawner.DespawnLocked(companion);
        }

        if (presence != PetPresence.Following)
        {
            return false;
        }

        if (!companion.Body.IsOut)
        {
            _spawner.SpawnLocked(owner, rules, pet!);
        }

        return true;
    }

    private PetOwner Owner(PlayerState state) => new(
        state.IsDead,
        state.Bout is not null,
        _isArenaWorld,
        state.SwimState != SwimState.Walking,
        _vehicles.IsAboard(state),
        _vehicles.IsRiding(state));
}
