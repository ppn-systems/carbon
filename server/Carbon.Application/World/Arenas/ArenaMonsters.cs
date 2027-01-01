// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Core;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Data;
using Carbon.Maps.Tower;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Arenas;

/// <summary>
/// The monsters of the closed arenas of a tower or rift world: raising a wave and sweeping a square clean. Call under
/// the world lock.
/// </summary>
internal sealed class ArenaMonsters
{
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly WorldSimulation _simulation;
    private readonly CreatureSystems _creatures;
    private readonly MonsterCatalog _creatureCatalog;
    private readonly float _tileSize;
    private readonly uint _monsterLayer;
    private readonly uint _playerLayer;
    private readonly Entity[] _hitScratch = new Entity[32];
    private readonly List<ulong> _sweepScratch = new(16);

    public ArenaMonsters(
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        WorldSimulation simulation,
        CreatureSystems creatures,
        MonsterCatalog creatureCatalog,
        float tileSize,
        uint monsterLayer,
        uint playerLayer)
    {
        _actorsByNetworkId = actorsByNetworkId;
        _simulation = simulation;
        _creatures = creatures;
        _creatureCatalog = creatureCatalog;
        _tileSize = tileSize;
        _monsterLayer = monsterLayer;
        _playerLayer = playerLayer;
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
                (int tileX, int tileY) = TileSpace.TileOf(at, _tileSize);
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
        in WaveMonster wave,
        int originX,
        int originY,
        int ordinal,
        float healthScale = 1f,
        float damageScale = 1f,
        float speedScale = 1f)
    {
        (string monsterId, int level, MonsterRank rank) = wave;
        if (!_creatureCatalog.TryGetIndex(monsterId, out ushort index))
        {
            return;
        }

        MonsterDefinition def = _creatureCatalog.GetDefinition(index);
        ScaledMonsterStats stats = _creatures.Spawner.Scaling.ComputeInArena(level, def, healthScale, damageScale, speedScale);
        (int x, int y) = rank == MonsterRank.Boss ? this.BossTile(originX, originY) : ArenaPlaces.SpawnPoint(ordinal);
        Vector2 position = TileSpace.Middle(originX + x, originY + y, _tileSize);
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

    /// <summary>The whole arena is in sight and nothing gives up: a wave cannot be waited out from a corner.</summary>
    public static void WidenReach(WorldSimulation simulation, Entity monster, float tileSize)
    {
        ref AiBrainComponent brain = ref simulation.Entities.GetComponent<AiBrainComponent>(monster);
        float reach = TowerArenaLayout.ArenaSize * tileSize * 1.5f;
        brain = brain with { AggroRadius = reach, LeashRadius = reach };
    }
}
