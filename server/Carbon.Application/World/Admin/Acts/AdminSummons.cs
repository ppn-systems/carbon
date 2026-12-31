// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Admin.Acts;

/// <summary>An operator summons monsters. Call under the world lock.</summary>
internal sealed class AdminSummons(
    AdminTargets targets,
    WorldSimulation simulation,
    ChunkWorld2D chunkWorld,
    MonsterCatalog creatureCatalog,
    CreatureSystems creatures,
    float tileSize) : IAdminAct
{
    public ReadOnlySpan<WorldAdminActionKind> Kinds => [WorldAdminActionKind.SummonCreature];

    public WorldAdminOutcome RunLocked(WorldAdminRequest request) => this.SummonCreatureLocked(request);

    private WorldAdminOutcome SummonCreatureLocked(WorldAdminRequest req)
    {
        string monsterId = req.StringArg0.Trim();
        if (string.IsNullOrEmpty(monsterId))
        {
            return WorldAdminOutcome.Failed(OpStatus.Invalid);
        }

        if (!this.TryFindMonster(monsterId, out ushort monsterIdx))
        {
            return WorldAdminOutcome.Failed(OpStatus.Invalid, monsterId);
        }

        int count = (int)Math.Clamp(req.IntArg0 <= 0L ? 1L : req.IntArg0, 1L, 20L);
        Vector2 origin = targets.OriginLocked(req.ActorConnectionId);
        Vector2 center = origin;
        if ((req.IntArg1 & 1L) != 0)
        {
            float tileX = (req.IntArg1 & 2L) != 0
                ? TileSpace.TileOf(origin.X, tileSize) + req.FloatArg0
                : req.FloatArg0;
            float tileY = (req.IntArg1 & 4L) != 0
                ? TileSpace.TileOf(origin.Y, tileSize) + req.FloatArg1
                : req.FloatArg1;
            if (AdminTileLimits.Refuse(tileX, tileY) is { } refused)
            {
                return refused;
            }

            center = new Vector2((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        }

        MonsterDefinition def = creatureCatalog.GetDefinition(monsterIdx);
        float originDist = Vector2.Distance(center, chunkWorld.SpawnWorldPosition);
        bool isNight = creatures.Spawner.IsNight;
        ScaledMonsterStats baseStats = creatures.Spawner.Scaling.Compute(originDist, isNight, def);
        MonsterRank rank = def.IsBoss ? MonsterRank.Boss : (def.IsElite ? MonsterRank.Elite : MonsterRank.Normal);
        ScaledMonsterStats stats = MonsterRankPolicy.ApplyRank(creatures.Spawner.Ranks, in baseStats, rank);
        this.Spawn(monsterIdx, center, stats, rank, count);

        return new WorldAdminOutcome(
            OpStatus.Ok,
            count.ToString(CultureInfo.InvariantCulture),
            def.Id,
            stats.Level.ToString(CultureInfo.InvariantCulture));
    }

    private bool TryFindMonster(string monsterId, out ushort monsterIdx)
    {
        if (creatureCatalog.TryGetIndex(monsterId, out monsterIdx))
        {
            return true;
        }

        ReadOnlySpan<MonsterDefinition> defs = creatureCatalog.Definitions;
        for (int i = 0; i < defs.Length; i++)
        {
            if (string.Equals(defs[i].Id, monsterId, StringComparison.OrdinalIgnoreCase))
            {
                monsterIdx = (ushort)i;
                return true;
            }
        }

        return false;
    }

    // One stands beside the centre, more stand in a ring around it.
    private void Spawn(ushort monsterIdx, Vector2 center, ScaledMonsterStats stats, MonsterRank rank, int count)
    {
        float spread = tileSize * 2f;
        for (int i = 0; i < count; i++)
        {
            float angle = MathF.Tau * i / Math.Max(1, count);
            Vector2 pos = count == 1 ? center + new Vector2(tileSize, 0f) : center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * spread);
            MonsterBirth birth = new(monsterIdx, pos, stats, WorldLayers.Monster, WorldLayers.Player)
            {
                Rank = rank,
                Traits = MonsterTraits.Summoned,
                IsSeen = true,
            };
            _ = MonsterFactory.Spawn(simulation, creatureCatalog, in birth);
        }
    }
}
