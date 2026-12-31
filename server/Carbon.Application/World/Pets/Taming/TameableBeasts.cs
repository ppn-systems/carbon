// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Pets.Combat;
using Carbon.Application.World.Treasure.Hunts;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Components;
using Carbon.Creatures.Pets;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets.Taming;

/// <summary>Which monsters are wild beasts anyone could ever tame (ADR-104 D1). Call under the world lock.</summary>
internal sealed class TameableBeasts(
    WorldSimulation simulation,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    LivingMonsters monsters,
    TreasureGuards guards)
{
    /// <summary>Whether <paramref name="candidate"/> is one, with who it is.</summary>
    public bool TryGetLocked(Entity candidate, PetRules rules, out ulong networkId, out NpcActorProfile profile)
    {
        networkId = 0UL;
        profile = default;
        if (!monsters.Includes(candidate) ||
            !simulation.TryGetNetworkIdentity(candidate, out NetworkIdentity identity) ||
            !actorsByNetworkId.TryGetValue(identity.NetworkId, out profile) ||
            profile.Rank >= MonsterRank.Elite || profile.IsBattleMonster || guards.IsGuardLocked(identity.NetworkId) ||
            !rules.TryGetTrait(profile.ArchetypeId, out _) ||
            (simulation.Entities.GetComponent<MonsterComponent>(candidate).Traits & MonsterTraits.Summoned) != 0)
        {
            return false;
        }

        networkId = identity.NetworkId;
        return true;
    }
}
