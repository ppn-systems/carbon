// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Pets;
using Carbon.Maps.Hydrology;

namespace Carbon.Application.World.Pets;

/// <summary>
/// Keeps a pet where its owner's state puts it (ADR-104 D5, D6): back from being knocked out, put away while the owner
/// rides, swims, duels or is dead, and out in the world otherwise. Call under the world lock.
/// </summary>
internal sealed class PetKeeper
{
    private readonly PetSpawner _spawner;
    private readonly IPlayerVehicles _vehicles;
    private readonly ICharacterChanges _changes;
    private readonly TimeProvider _time;
    private readonly bool _isArenaWorld;

    public PetKeeper(PetSpawner spawner, IPlayerVehicles vehicles, ICharacterChanges changes, TimeProvider time, bool isArenaWorld)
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
        if (pet is not null)
        {
            if (pet.IsKnockedOut && pet.TryRecover(_time.GetUtcNow().ToUnixTimeMilliseconds()))
            {
                companion.News.Tell(PetResult.Recovered);
                _changes.MarkDirty(owner, inventoryChanged: false);
            }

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
