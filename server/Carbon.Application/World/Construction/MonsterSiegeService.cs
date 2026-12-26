// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.Networking;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Entities;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

using Carbon.Application.World.WorldBoss;

namespace Carbon.Application.World.Construction;

/// <summary>Traps that hurt monsters and monsters that break structures (ADR-096).</summary>
internal sealed class MonsterSiegeService
{
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly ConstructionService _construction;
    private readonly DefenceGrounds _defence;
    private readonly CombatService _combat;
    private readonly MonsterDeathService _deaths;
    private readonly IWorldClock _clock;
    private readonly WorldBossService _worldBoss;
    private readonly ushort _tickRate;
    private readonly float _tileSize;

    private readonly List<ulong> _killedByTrapScratch = new(4);

    /// <summary>Initializes a new instance of the <see cref="MonsterSiegeService"/> class.</summary>
    public MonsterSiegeService(
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        ChunkWorld2D chunkWorld,
        ConstructionService construction,
        DefenceGrounds defence,
        CombatService combat,
        MonsterDeathService deaths,
        IWorldClock clock,
        WorldBossService worldBoss,
        ushort tickRate,
        float tileSize)
    {
        _simulation = simulation;
        _actorsByNetworkId = actorsByNetworkId;
        _chunkWorld = chunkWorld;
        _construction = construction;
        _defence = defence;
        _combat = combat;
        _deaths = deaths;
        _clock = clock;
        _worldBoss = worldBoss;
        _tickRate = tickRate;
        _tileSize = tileSize;
    }

    /// <summary>Hurts monsters on traps, and lets chasing monsters break what stands in their way.</summary>
    public void Step()
    {
        if (_actorsByNetworkId.Count == 0)
        {
            return;
        }

        bool checkSiegeThisTick = (_clock.CurrentTick % _tickRate) == 0UL;
        bool hasTraps = _chunkWorld.Buildings.FiresAndTraps.HasActiveTraps;
        if (!checkSiegeThisTick && !hasTraps)
        {
            return;
        }

        _killedByTrapScratch.Clear();
        float invTile = 1f / _tileSize;

        foreach (KeyValuePair<ulong, NpcActorProfile> kvp in _actorsByNetworkId)
        {
            NpcActorProfile meta = kvp.Value;
            if (meta.Kind != EntityKind.Monster)
            {
                continue;
            }

            if (!_simulation.TryGetEntityByNetworkId(kvp.Key, out Entity ent) ||
                !_simulation.Entities.IsAlive(ent) ||
                !_simulation.Entities.HasTransform(ent))
            {
                continue;
            }

            Vector2 pos = _simulation.Entities.GetTransform(ent).Position;
            int mtx = (int)MathF.Floor(pos.X * invTile);
            int mty = (int)MathF.Floor(pos.Y * invTile);

            // ADR-096: a battle monster only touches the plot under attack; RaidSiege drives its siege.
            if (hasTraps && kvp.Key != _worldBoss.NetworkId &&
                (!meta.IsBattleMonster || _defence.PlotAt(mtx, mty) is not null) &&
                _construction.TryGetTrapDamage(mtx, mty, out float trapDamage) &&
                _simulation.Entities.HasHealth(ent))
            {
                HealthComponent hp = _simulation.Entities.GetHealth(ent);
                if (!hp.IsDead)
                {
                    HealthComponent damaged = new(MathF.Max(0f, hp.Current - trapDamage), hp.Max);
                    _simulation.Entities.SetHealth(ent, in damaged);
                    _simulation.MarkDirty(ent, EntityDirtyMask.Health);
                    _combat.QueueCombatHit(pos, kvp.Key, kvp.Key, trapDamage, damaged.Current, isCritical: false, isKilled: damaged.IsDead);
                    _ = _construction.DamageStructureFromMonster(mtx, mty, 1_000f);
                    if (damaged.IsDead)
                    {
                        _killedByTrapScratch.Add(kvp.Key);
                        continue;
                    }
                }
            }

            if (checkSiegeThisTick && !meta.IsBattleMonster &&
                _simulation.Entities.TryGetComponent(ent, out AiBrainComponent brain) &&
                brain.State == AiState.Chase &&
                brain.TargetEntity.IsValid &&
                _simulation.Entities.HasTransform(brain.TargetEntity))
            {
                Vector2 targetPos = _simulation.Entities.GetTransform(brain.TargetEntity).Position;
                Vector2 delta = targetPos - pos;
                int stepX = MathF.Abs(delta.X) >= MathF.Abs(delta.Y) ? Math.Sign(delta.X) : 0;
                int stepY = MathF.Abs(delta.Y) > MathF.Abs(delta.X) ? Math.Sign(delta.Y) : 0;
                if (stepX != 0 || stepY != 0)
                {
                    int targetTileX = mtx + stepX;
                    int targetTileY = mty + stepY;
                    if (_chunkWorld.Buildings.TryGetStructure(targetTileX, targetTileY, out StructureTile targetStruct) &&
                        targetStruct.IsSolid &&
                        targetStruct.Category != StructureCategory.Door)
                    {
                        _ = _construction.DamageStructureFromMonster(targetTileX, targetTileY, MathF.Max(10f, meta.AttackDamage));
                    }
                }
            }
        }

        // Not in the loop above: a death takes its actor out of the table.
        for (int i = 0; i < _killedByTrapScratch.Count; i++)
        {
            if (_simulation.TryGetEntityByNetworkId(_killedByTrapScratch[i], out Entity dead))
            {
                _deaths.Die(dead);
            }
        }
    }
}
