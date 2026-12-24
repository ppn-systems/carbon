// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Mounts on the client (ADR-105 D6): the held item, the ground and the status effects are all known here, so prediction
/// rides at the server's speed from the same input that selects or puts away the mount.
/// </summary>
public sealed partial class MultiplayerSession
{
    // The multiplier of the mount held where it can be ridden, whether or not a hit has thrown the rider; 0 otherwise.
    // Judged at the predicted position, where the next input's speed is taken. Called under the world lock.
    private float LocalMountSpeed()
    {
        const CharacterTraits Flying = CharacterTraits.CreativeMode | CharacterTraits.CreativeFlying;
        if (this.LocalDeath is not null || (_local.Traits & Flying) == Flying ||
            _duels.Current is { Phase: DuelPhase.Countdown or DuelPhase.Fighting } ||
            _world.ChunkWorld is null || _world.Simulation is null || !_world.Simulation.Entities.IsAlive(_avatar.Entity))
        {
            return 0f;
        }

        float speed = MountRules.SpeedOf(_gameData.Items.Rules, _inventory, _selectedSlot);
        return speed > 0f &&
            MountRules.AllowsRiding(_world.ChunkWorld, _world.Kind, _world.GeneratorKind, _world.Simulation.Entities.GetTransform(_avatar.Entity).Position)
                ? speed
                : 0f;
    }

    private bool IsLocalUnsaddled() => this.HasUnsaddled(_localStatusEffects);

    private bool HasUnsaddled(LocalStatusEffect[] effects)
    {
        StatusEffectCatalog definitions = _statusEffectDefinitions;
        for (int i = 0; i < effects.Length; i++)
        {
            if (definitions.TryGet(effects[i].EffectId, out StatusEffectDefinition def) &&
                string.Equals(def.Key, MountRules.UnsaddledEffectKey, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsRidingNow()
    {
        lock (_world.Gate)
        {
            return !this.IsLocalUnsaddled() && this.LocalMountSpeed() > 0f;
        }
    }
}
