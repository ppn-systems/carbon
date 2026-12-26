// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat;

/// <summary>
/// What the death of a monster is and who is credited with it. Every death goes through <see cref="Die"/>, whatever
/// killed the monster: a blow, a shot, a pulse, a trap. What is only taken away (despawn, weather, taming, the end of a
/// hunt) does not die and does not come here. Call under the world lock.
/// </summary>
internal sealed class MonsterDeathService
{
    private readonly WorldSimulation _simulation;
    private readonly RecentHurters _hurters;
    private readonly KillClaims _claims;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly MonsterRewardService _rewards;

    /// <summary>Initializes a new instance of the <see cref="MonsterDeathService"/> class.</summary>
    public MonsterDeathService(
        WorldSimulation simulation,
        RecentHurters hurters,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        KillClaims claims,
        MonsterRewardService rewards)
    {
        _simulation = simulation;
        _hurters = hurters;
        _actorsByNetworkId = actorsByNetworkId;
        _claims = claims;
        _rewards = rewards;
    }

    /// <summary>A hit that took health: notes who hurt the monster and pays what the hit itself earns.</summary>
    public void OnHurt(PlayerState attacker, ulong monsterNetworkId, float effectiveDamage, bool isKilled)
    {
        _hurters.Note(attacker, monsterNetworkId);
        _rewards.OnDamaged(attacker, monsterNetworkId, effectiveDamage, isKilled);
    }

    /// <summary>
    /// The monster dies and leaves the world. The death always counts: a claimed monster is told to its owner and a dead
    /// warden frees its chest. Loot, experience and credit go to the last player who hurt it and is still in this world;
    /// with nobody to credit nothing drops and nothing is paid (ADR-091). Dying twice is nothing.
    /// </summary>
    public void Die(Entity monster)
    {
        if (!_simulation.Entities.IsAlive(monster) || !_simulation.TryGetNetworkIdentity(monster, out NetworkIdentity identity))
        {
            return;
        }

        Vector2 position = _simulation.Entities.HasTransform(monster) ? _simulation.Entities.GetTransform(monster).Position : default;

        if (!_claims.TryTakeKill(identity.NetworkId))
        {
            this.Settle(monster, identity.NetworkId, position);
        }

        _simulation.DespawnEntity(monster);
    }

    private void Settle(Entity monster, ulong networkId, Vector2 position)
    {
        if (_claims.TryTakeArenaKill(position))
        {
            _ = _actorsByNetworkId.Remove(networkId);
            return;
        }

        if (!_actorsByNetworkId.Remove(networkId, out NpcActorProfile meta))
        {
            return;
        }

        _claims.Died(in meta);
        if (!_claims.PaysNoKill(in meta) && _hurters.Credited(monster) is { } credited)
        {
            _rewards.Pay(credited, networkId, in meta, position);
        }
    }
}
