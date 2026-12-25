// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Monsters;
using Carbon.Creatures;
using Carbon.Simulation.World;
using System;
using Carbon.AI.Components;
using Carbon.Application.World.Actors;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Tower;
using Carbon.Simulation.ECS;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace Carbon.Application.World.Arenas;

/// <summary>
/// What the closed arenas of a tower or rift world share: raising a wave, sweeping a square clean, and sending players
/// who are done back home after the tick. Call under the world lock unless said otherwise.
/// </summary>
internal sealed class ArenaGrounds
{
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly WorldSimulation _simulation;
    private readonly CreatureSystems _creatures;
    private readonly MonsterCatalog _creatureCatalog;
    private readonly float _tileSize;
    private readonly uint _monsterLayer;
    private readonly uint _playerLayer;
    private readonly MonsterSpawnService _monsters;
    private readonly Entity[] _hitScratch = new Entity[32];
    private readonly List<ulong> _sweepScratch = new(16);
    private readonly HashSet<ulong> _sentOut = new();
    private List<ulong> _pendingReturns = new(4);
    private List<ulong> _dispatchReturns = new(4);
    private bool _pendingSave;
    private bool _dispatchSave;
    private Func<ulong, Task>? _returnCallback;

    public ArenaGrounds(
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        WorldSimulation simulation,
        CreatureSystems creatures,
        MonsterCatalog creatureCatalog,
        float tileSize,
        uint monsterLayer,
        uint playerLayer,
        MonsterSpawnService monsters)
    {
        _actorsByNetworkId = actorsByNetworkId;
        _simulation = simulation;
        _creatures = creatures;
        _creatureCatalog = creatureCatalog;
        _tileSize = tileSize;
        _monsterLayer = monsterLayer;
        _playerLayer = playerLayer;
        _monsters = monsters;
    }

    public void SetReturnCallback(Func<ulong, Task> callback) => _returnCallback = callback;

    public void BindSpawned() => _monsters.BindSpawned();

    /// <summary>Queues the move home of a player who is done here, once.</summary>
    /// <returns>Whether this call queued it.</returns>
    public bool SendOut(ulong connectionId)
    {
        if (!_sentOut.Add(connectionId))
        {
            return false;
        }

        _pendingReturns.Add(connectionId);
        return true;
    }

    /// <summary>The connection arrived or left, so it can be sent out again.</summary>
    public void Forget(ulong connectionId) => _ = _sentOut.Remove(connectionId);

    /// <summary>Asks for arena progress to be stored after this tick.</summary>
    public void RequestProgressSave() => _pendingSave = true;

    /// <summary>Hands what this tick queued to the dispatch side. Call under the world lock.</summary>
    public void SwapLocked()
    {
        (_dispatchReturns, _pendingReturns) = (_pendingReturns, _dispatchReturns);
        _pendingReturns.Clear();
        (_dispatchSave, _pendingSave) = (_pendingSave, false);
    }

    /// <summary>Starts the queued moves home. Call after the world lock is released.</summary>
    /// <returns>Whether progress should be stored now.</returns>
    public bool Dispatch()
    {
        for (int i = 0; i < _dispatchReturns.Count; i++)
        {
            _ = _returnCallback?.Invoke(_dispatchReturns[i]);
        }

        _dispatchReturns.Clear();
        bool save = _dispatchSave;
        _dispatchSave = false;
        return save;
    }

    /// <summary>Removes every monster, projectile and loot stack of a square arena. Never called inside the simulation step.</summary>
    public void ClearSquare(int originX, int originY, int size)
    {
        _sweepScratch.Clear();
        foreach (KeyValuePair<ulong, NpcActorProfile> kvp in _actorsByNetworkId)
        {
            if (kvp.Value.Kind == EntityKind.Monster &&
                _simulation.TryGetEntityByNetworkId(kvp.Key, out Entity monster) &&
                _simulation.Entities.HasTransform(monster))
            {
                Vector2 at = _simulation.Entities.GetTransform(monster).Position;
                int tileX = (int)MathF.Floor(at.X / _tileSize);
                int tileY = (int)MathF.Floor(at.Y / _tileSize);
                if (tileX >= originX && tileX < originX + size && tileY >= originY && tileY < originY + size)
                {
                    _sweepScratch.Add(kvp.Key);
                }
            }
        }

        foreach (ulong networkId in _sweepScratch)
        {
            _ = _actorsByNetworkId.Remove(networkId);
            if (_simulation.TryGetEntityByNetworkId(networkId, out Entity monster))
            {
                _simulation.DespawnEntity(monster);
            }
        }

        Vector2 center = new((originX + (size / 2f)) * _tileSize, (originY + (size / 2f)) * _tileSize);
        _simulation.Overlaps.Circle(
            center,
            size * _tileSize,
            _hitScratch,
            out int count,
            WorldLayers.Loot | WorldLayers.Projectile);
        for (int i = 0; i < count; i++)
        {
            _simulation.DespawnEntity(_hitScratch[i]);
        }
    }

    /// <summary>
    /// Raises one monster of a wave in the arena whose top left walkable tile is (<paramref name="originX"/>,
    /// <paramref name="originY"/>): a boss in its place, any other at spawn point <paramref name="ordinal"/>.
    /// </summary>
    public void SpawnMonster(
        string monsterId,
        int level,
        MonsterRank rank,
        int originX,
        int originY,
        int ordinal,
        float healthScale = 1f,
        float damageScale = 1f,
        float speedScale = 1f)
    {
        if (!_creatureCatalog.TryGetIndex(monsterId, out ushort index))
        {
            return;
        }

        MonsterDefinition def = _creatureCatalog.GetDefinition(index);
        ScaledMonsterStats stats = StatsAt(def, _creatures.Spawner.Scaling.Config.StatCurves, level, healthScale, damageScale, speedScale);
        (int x, int y) = rank == MonsterRank.Boss ? this.BossTile(originX, originY) : ArenaPlaces.SpawnPoint(ordinal);
        Vector2 position = new((originX + x + 0.5f) * _tileSize, (originY + y + 0.5f) * _tileSize);
        MonsterBirth birth = new(index, position, stats, _monsterLayer, _playerLayer) { Rank = rank, IsSeen = true };
        Entity monster = MonsterFactory.Spawn(_simulation, _creatureCatalog, in birth);
        WidenReach(_simulation, monster, _tileSize);
    }

    // Where a boss stands now: clear of everybody who is in the square.
    private (int X, int Y) BossTile(int originX, int originY)
    {
        ComponentPool<SpawnAnchorComponent> players = _simulation.Entities.GetPool<SpawnAnchorComponent>();
        ReadOnlySpan<int> slots = players.EntitySlots;
        Span<Vector2> everybody = stackalloc Vector2[16];
        int count = 0;
        for (int i = 0; i < slots.Length && count < everybody.Length; i++)
        {
            Entity player = _simulation.Entities.GetEntity(slots[i]);
            if (!player.IsValid || !_simulation.Entities.HasTransform(player))
            {
                continue;
            }

            Vector2 at = (_simulation.Entities.GetTransform(player).Position / _tileSize) - new Vector2(originX, originY);
            if (at.X >= 0f && at.Y >= 0f && at.X < TowerArenaLayout.ArenaSize && at.Y < TowerArenaLayout.ArenaSize)
            {
                everybody[count++] = at;
            }
        }

        return ArenaPlaces.BossTile(everybody[..count]);
    }

    /// <summary>The stats of a monster in an arena: the curves at its level, without the distance from the spawn or the night.</summary>
    public static ScaledMonsterStats StatsAt(
        MonsterDefinition def,
        StatCurvesConfig curves,
        int level,
        float healthScale = 1f,
        float damageScale = 1f,
        float speedScale = 1f) => new(
            level,
            BandIndex: 0,
            MaxHealth: def.Stats.Hp * curves.Hp.Evaluate(level) * healthScale,
            Damage: def.Stats.Damage * curves.Damage.Evaluate(level) * damageScale,
            Armor: def.Stats.Armor * curves.Armor.Evaluate(level),
            MoveSpeed: def.Stats.Speed * curves.Speed.Evaluate(level) * speedScale,
            IsNight: false);

    /// <summary>The whole arena is in sight and nothing gives up: a wave cannot be waited out from a corner.</summary>
    public static void WidenReach(WorldSimulation simulation, Entity monster, float tileSize)
    {
        ref AiBrainComponent brain = ref simulation.Entities.GetComponent<AiBrainComponent>(monster);
        float reach = TowerArenaLayout.ArenaSize * tileSize * 1.5f;
        brain = brain with { AggroRadius = reach, LeashRadius = reach };
    }
}
