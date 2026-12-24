// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Simulation.ECS.Systems;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Boats on the client (ADR-094 D5): the held item and the depth are both known here, so prediction sails at the
/// server's speed from the same input that selects or puts away the boat.
/// </summary>
public sealed partial class MultiplayerSession
{
    // The speed of the held boat; 0 without one, when dead or flying.
    private float LocalHullSpeed()
    {
        const CharacterTraits Flying = CharacterTraits.CreativeMode | CharacterTraits.CreativeFlying;
        return this.LocalDeath is not null || (_local.Traits & Flying) == Flying
            ? 0f
            : BoatRules.HullSpeedOf(_gameData.Items.Rules, _inventory.Container, _inventory.SelectedSlot);
    }

    private bool IsAboardNow()
    {
        lock (_world.Gate)
        {
            return this.IsLocalAboard();
        }
    }

    // Judged at the predicted position, where the next input's speed is taken.
    private bool IsLocalAboard()
    {
        if (_world.Simulation is null || !_world.Simulation.Entities.IsAlive(_avatar.Entity))
        {
            return false;
        }

        return MovementSystem.IsAfloat(this.LocalHullSpeed(), _world.Simulation.Entities.GetTransform(_avatar.Entity).Position, _world.ChunkWorld);
    }
}
