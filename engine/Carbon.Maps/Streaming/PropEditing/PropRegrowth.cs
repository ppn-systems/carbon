// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>Brings felled and mined props back, and grows trees, when their tick has come (ADR-040 D1).</summary>
internal sealed class PropRegrowth
{
    private readonly Lock _gate;
    private readonly ChunkDeltaStore _deltas;
    private readonly ChunkStreamer _streamer;
    private readonly BuildingGrid _buildings;
    private readonly ConstructionLedger _construction;
    private readonly List<int> _respawnKeysScratch = [];

    public PropRegrowth(
        Lock gate,
        ChunkDeltaStore deltas,
        ChunkStreamer streamer,
        BuildingGrid buildings,
        ConstructionLedger construction)
    {
        _gate = gate;
        _deltas = deltas;
        _streamer = streamer;
        _buildings = buildings;
        _construction = construction;
    }

    public int ProcessPropRespawns(
        ulong currentTick,
        PropRegrowthRules rules,
        int tickRate,
        Func<int, int, bool>? isTileBlocked,
        Func<int, int, bool>? isTileWatched,
        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)>? respawnedProps)
    {
        int respawned = 0;
        ulong retryAt = currentTick + rules.BlockedRetryTicks(tickRate);
        ArgumentNullException.ThrowIfNull(rules);
        lock (_gate)
        {
            ReadOnlySpan<ChunkDelta> all = _deltas.All;
            for (int i = 0; i < all.Length; i++)
            {
                ChunkDelta delta = all[i];
                if (delta.Props.PendingRespawnCount == 0)
                {
                    continue;
                }

                respawned += this.ProcessDeltaRespawns(delta, currentTick, retryAt, rules, tickRate, isTileBlocked, isTileWatched, respawnedProps);
            }

            _respawnKeysScratch.Clear();
        }

        return respawned;
    }

    private int ProcessDeltaRespawns(
        ChunkDelta delta,
        ulong currentTick,
        ulong retryAt,
        PropRegrowthRules rules,
        int tickRate,
        Func<int, int, bool>? isTileBlocked,
        Func<int, int, bool>? isTileWatched,
        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)>? respawnedProps)
    {
        _respawnKeysScratch.Clear();
        if (delta.Props.CollectDueRespawns(currentTick, _respawnKeysScratch) == 0)
        {
            return 0;
        }

        bool resident = _streamer.TryGet(delta.ChunkX, delta.ChunkY, out Chunk2D? chunk) && chunk is not null;
        int baseTx = delta.ChunkX * Chunk2D.Size;
        int baseTy = delta.ChunkY * Chunk2D.Size;
        int respawned = 0;

        for (int k = 0; k < _respawnKeysScratch.Count; k++)
        {
            if (this.TryProcessSingleRespawn(
                delta,
                resident ? chunk : null,
                _respawnKeysScratch[k],
                baseTx,
                baseTy,
                currentTick,
                retryAt,
                rules,
                tickRate,
                isTileBlocked,
                isTileWatched,
                respawnedProps))
            {
                respawned++;
            }
        }

        return respawned;
    }

    private bool TryProcessSingleRespawn(
        ChunkDelta delta,
        Chunk2D? chunk,
        int key,
        int baseTx,
        int baseTy,
        ulong currentTick,
        ulong retryAt,
        PropRegrowthRules rules,
        int tickRate,
        Func<int, int, bool>? isTileBlocked,
        Func<int, int, bool>? isTileWatched,
        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)>? respawnedProps)
    {
        int lx = key & Chunk2D.SizeMask;
        int ly = key >> Chunk2D.SizeBits;
        int tx = baseTx + lx;
        int ty = baseTy + ly;
        TreeGrowth growth = delta.Props.GrowthAt(key);
        if ((_buildings.TryGetStructure(tx, ty, out StructureTile structure) && structure.IsOccupied) ||
            _construction.IsReserved(tx, ty) ||
            (isTileBlocked is not null && isTileBlocked(tx, ty)) ||
            (growth.Stage != TreeGrowthStage.Mature && isTileWatched is not null && isTileWatched(tx, ty)))
        {
            delta.Props.DeferRespawn(key, retryAt);
            return false;
        }

        int pIdx = chunk is not null ? chunk.Props.FindIndexAt(lx, ly) : -1;
        TreeGrowthStage next = TreeGrowthRules.NextStage(growth.Stage);
        if (growth.Stage != TreeGrowthStage.Mature && next != TreeGrowthStage.Mature)
        {
            // One stage further: the delta keeps the tree type, so this works while the chunk is not loaded.
            PropDestructibility grown = rules.Trees.StateOf(growth.Type, next);
            delta.Props.SetPropState(lx, ly, grown, currentTick + rules.Trees.StageTicks(next, tickRate), new TreeGrowth(next, growth.Type));
            if (pIdx >= 0)
            {
                chunk!.Props.Set(pIdx, chunk.Props[pIdx] with { Destructibility = grown, GrowthStage = next });
            }

            respawnedProps?.Add((tx, ty, delta.Revision, grown.CurrentDurability, next));
            return true;
        }

        if (!delta.Props.CompleteRespawn(key))
        {
            return false;
        }

        float durability = growth.Stage != TreeGrowthStage.Mature ? MapProp.BaselineDestructibility(growth.Type).MaxDurability : 100f;
        if (pIdx >= 0)
        {
            MapProp prop = chunk!.Props[pIdx];
            PropDestructibility baseline = MapProp.BaselineDestructibility(prop.Type);
            durability = baseline.MaxDurability;
            chunk.Props.Set(pIdx, prop with { Destructibility = baseline, GrowthStage = TreeGrowthStage.Mature });
        }

        respawnedProps?.Add((tx, ty, delta.Revision, durability, TreeGrowthStage.Mature));
        return true;
    }
}
