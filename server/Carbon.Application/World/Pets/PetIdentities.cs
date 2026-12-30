// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Frozen;
using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Visibility;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Pets;

namespace Carbon.Application.World.Pets;

/// <summary>Whose pet a network id is, and what those who see it are told about it. Call under the world lock.</summary>
internal sealed class PetIdentities
{
    private readonly Dictionary<ulong, PlayerState> _owners = new();
    private readonly FrozenDictionary<ushort, string> _monsterIdByArchetype;
    private readonly MonsterCatalog _monsters;
    private readonly PetRules? _rules;

    public PetIdentities(FrozenDictionary<ushort, string> monsterIdByArchetype, MonsterCatalog monsters, PetRules? rules)
    {
        _monsterIdByArchetype = monsterIdByArchetype;
        _monsters = monsters;
        _rules = rules;
    }

    /// <summary>A pet of <paramref name="owner"/> took <paramref name="networkId"/>.</summary>
    public void Add(ulong networkId, PlayerState owner) => _owners[networkId] = owner;

    /// <summary>The pet with <paramref name="networkId"/> left the world.</summary>
    public void Remove(ulong networkId) => _owners.Remove(networkId);

    public bool TryResolve(ulong networkId, out SpawnIdentity identity)
    {
        if (!_owners.TryGetValue(networkId, out PlayerState? owner) || owner.Companion.Body.Record is not { } pet ||
            !_monsterIdByArchetype.TryGetValue(pet.Species, out string? monsterId) ||
            !_monsters.TryGetIndex(monsterId, out ushort index))
        {
            identity = default;
            return false;
        }

        PetTrait trait = PetTrait.None;
        _ = _rules?.TryGetTrait(pet.Species, out trait);

        // A pet has no gear: the weapon upgrade byte carries its trait, so everyone sees a glowing one glow.
        identity = SpawnIdentity.Unknown with
        {
            Kind = EntityKind.Pet,
            Name = _monsters.GetDefinition(index).DisplayName,
            Archetype = pet.Species,
            Level = pet.Level,
            WeaponUpgrade = (byte)trait,
        };
        return true;
    }
}
