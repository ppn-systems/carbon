// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Combat;
using Carbon.Combat.Components;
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
    private readonly PlayerRegistry _players;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly Func<ulong, bool> _takeGuardKill;
    private readonly Func<ulong, bool> _takeBossKill;
    private readonly MonsterRewardService _rewards;
    private readonly bool _isArenaWorld;
    private readonly Action<Vector2> _arenaKill;
    private readonly Action<ushort, Vector2> _monsterDied;

    /// <summary>Initializes a new instance of the <see cref="MonsterDeathService"/> class.</summary>
    public MonsterDeathService(
        WorldSimulation simulation,
        PlayerRegistry players,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        Func<ulong, bool> takeGuardKill,
        Func<ulong, bool> takeBossKill,
        MonsterRewardService rewards,
        bool isArenaWorld,
        Action<Vector2> arenaKill,
        Action<ushort, Vector2> monsterDied)
    {
        _simulation = simulation;
        _players = players;
        _actorsByNetworkId = actorsByNetworkId;
        _takeGuardKill = takeGuardKill;
        _takeBossKill = takeBossKill;
        _rewards = rewards;
        _isArenaWorld = isArenaWorld;
        _arenaKill = arenaKill;
        _monsterDied = monsterDied;
    }

    /// <summary>A hit that took health: notes who hurt the monster and pays what the hit itself earns.</summary>
    public void OnHurt(PlayerState attacker, ulong monsterNetworkId, float effectiveDamage, bool isKilled)
    {
        this.NoteHurt(attacker, monsterNetworkId);
        _rewards.OnDamaged(attacker, monsterNetworkId, effectiveDamage, isKilled);
    }

    /// <summary>Remembers that <paramref name="attacker"/> hurt the monster.</summary>
    public void NoteHurt(PlayerState attacker, ulong monsterNetworkId)
    {
        if (!_simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity monster))
        {
            return;
        }

        _ = _simulation.Entities.TryGetComponent(monster, out RecentHurtersComponent hurters);
        _simulation.Entities.SetComponent(monster, RecentHurtersRule.Note(hurters, attacker.SourceCharacter.Id));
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

        // A treasure guard (ADR-088 D2) and the event boss (ADR-102) settle their own accounts.
        if (!_takeGuardKill(identity.NetworkId) && !_takeBossKill(identity.NetworkId))
        {
            this.Settle(monster, identity.NetworkId, position);
        }

        _simulation.DespawnEntity(monster);
    }

    private void Settle(Entity monster, ulong networkId, Vector2 position)
    {
        // ADR-095 D5, ADR-106 D6: an arena monster pays nothing and counts for nothing.
        if (_isArenaWorld)
        {
            _arenaKill(position);
            _ = _actorsByNetworkId.Remove(networkId);
            return;
        }

        if (!_actorsByNetworkId.Remove(networkId, out NpcActorProfile meta))
        {
            return;
        }

        _monsterDied(meta.ArchetypeId, meta.HomePos); // ADR-126 D2: a dead warden frees its chest to refill.

        // ADR-096 D5: battle monsters pay nothing and count for nothing.
        if (!meta.IsBattleMonster && this.FindCredited(monster) is { } credited)
        {
            _rewards.Pay(credited, networkId, in meta, position);
        }
    }

    private PlayerState? FindCredited(Entity monster)
    {
        if (!_simulation.Entities.TryGetComponent(monster, out RecentHurtersComponent hurters))
        {
            return null;
        }

        for (int i = 0; i < RecentHurtersComponent.Capacity && hurters[i] != Guid.Empty; i++)
        {
            if (_players.FindByCharacter(hurters[i]) is { } player)
            {
                return player;
            }
        }

        return null;
    }
}
