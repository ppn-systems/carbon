// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Pets;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Pets.Taming;

/// <summary>Keeps who fought each tameable beast, in the beast's actor profile. Call under the world lock.</summary>
internal sealed class TameClaims
{
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly PetRules? _rules;

    public TameClaims(WorldSimulation simulation, Dictionary<ulong, NpcActorProfile> actorsByNetworkId, PetRules? rules)
    {
        _simulation = simulation;
        _actorsByNetworkId = actorsByNetworkId;
        _rules = rules;
    }

    /// <summary>
    /// Notes damage that counts toward taming and returns the profile with it. Only a tameable beast keeps count; a hit that
    /// found it unhurt starts a new fight.
    /// </summary>
    public NpcActorProfile NoteDamageLocked(PlayerState attacker, ulong monsterNetworkId, NpcActorProfile meta, float damage)
    {
        if (damage <= 0f || meta.Rank >= MonsterRank.Elite || _rules is not { } rules || !rules.TryGetTrait(meta.ArchetypeId, out _) ||
            !_simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity monster) || !_simulation.Entities.HasHealth(monster))
        {
            return meta;
        }

        TameClaim claim = meta.Tame;
        HealthComponent hp = _simulation.Entities.GetHealth(monster);
        claim.Record(attacker.Session.CharacterId, damage, fresh: hp.Current + damage >= hp.Max);
        meta = meta with { Tame = claim };
        _actorsByNetworkId[monsterNetworkId] = meta;
        return meta;
    }
}
