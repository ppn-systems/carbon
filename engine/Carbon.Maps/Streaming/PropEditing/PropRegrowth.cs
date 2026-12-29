// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>Brings felled and mined props back, and grows trees, when their tick has come (ADR-040 D1).</summary>
public sealed class PropRegrowth
{
    private readonly Lock _gate;
    private readonly ChunkDeltaStore _deltas;
    private readonly ChunkStreamer _streamer;
    private readonly TakenGround _taken;
    private readonly List<ChunkDelta> _dueChunks = [];
    private readonly List<int> _respawnKeysScratch = [];

    internal PropRegrowth(
        Lock gate,
        ChunkDeltaStore deltas,
        ChunkStreamer streamer,
        TakenGround taken)
    {
        _gate = gate;
        _deltas = deltas;
        _streamer = streamer;
        _taken = taken;
    }

    /// <summary>
    /// Restores destroyed props whose respawn tick has been reached and grows due trees one stage (ADR-040 D1: stump,
    /// sapling, young, mature), optionally collecting each changed prop for replication. A prop never comes back or grows
    /// inside a structure, on a construction site, or on a tile <paramref name="isTileBlocked"/> reports (e.g. a player
    /// stands there). A prop also waits while <paramref name="isTileWatched"/> reports a player within the radius the rules
    /// give it (<see cref="PropRegrowthRules.WatchedWithinTiles"/>), so nothing grows in front of them. A prop that waits tries again after the rules' blocked retry delay. Allocation-free once
    /// the destination has capacity: a resident chunk is changed in place, and a chunk that is not resident applies the
    /// delta when it next loads.
    /// </summary>
    /// <param name="currentTick">Current simulation tick.</param>
    /// <param name="rules">Regrowth rules: stage durations and durabilities, retry delay.</param>
    /// <param name="tickRate">World ticks per second.</param>
    /// <param name="isTileBlocked">Optional check of a world tile (X, Y) the caller knows is occupied.</param>
    /// <param name="isTileWatched">Optional check of whether a living player is within a radius (tiles) of a world tile (X, Y).</param>
    /// <param name="respawnedProps">Optional destination for the changed props: tile, chunk revision, durability and stage.</param>
    /// <returns>The total number of props respawned or grown.</returns>
    public int ProcessPropRespawns(
        ulong currentTick,
        PropRegrowthRules rules,
        int tickRate,
        Func<int, int, bool>? isTileBlocked,
        Func<int, int, int, bool>? isTileWatched,
        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)>? respawnedProps)
    {
        ArgumentNullException.ThrowIfNull(rules);
        int respawned = 0;
        ulong retryAt = currentTick + rules.BlockedRetryTicks(tickRate);
        lock (_gate)
        {
            _deltas.CollectDue(_deltas.Respawns, currentTick, _dueChunks);
            for (int i = 0; i < _dueChunks.Count; i++)
            {
                ChunkDelta delta = _dueChunks[i];
                respawned += this.ProcessDeltaRespawns(delta, currentTick, retryAt, rules, tickRate, isTileBlocked, isTileWatched, respawnedProps);
                delta.Props.ReportEarliest();
            }

            _respawnKeysScratch.Clear();
        }

        return respawned;
    }

    /// <summary>
    /// Lets <paramref name="ticks"/> pass at once for everything that waits to grow or come back (ADR-200 D9): a tree goes
    /// through every stage the time allows, what is watched or built over waits as ever, and what is left to wait waits that
    /// much less. No tick is run.
    /// </summary>
    /// <param name="ticks">The ticks that passed.</param>
    /// <param name="currentTick">Current simulation tick.</param>
    /// <param name="rules">Regrowth rules.</param>
    /// <param name="tickRate">World ticks per second.</param>
    /// <param name="isTileBlocked">As in <see cref="ProcessPropRespawns"/>.</param>
    /// <param name="isTileWatched">As in <see cref="ProcessPropRespawns"/>.</param>
    /// <param name="changedProps">Destination for the changed props.</param>
    /// <param name="changedChunks">Destination for the chunks whose waits changed, to be saved.</param>
    public void Pass(
        ulong ticks,
        ulong currentTick,
        PropRegrowthRules rules,
        int tickRate,
        Func<int, int, bool>? isTileBlocked,
        Func<int, int, int, bool>? isTileWatched,
        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)> changedProps,
        List<(int ChunkX, int ChunkY)> changedChunks)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(changedChunks);
        ulong until = currentTick + ticks;
        ulong retryAt = until + rules.BlockedRetryTicks(tickRate);
        List<int> pending = [];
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

                pending.Clear();
                delta.Props.CollectPending(pending);
                bool resident = _streamer.TryGet(delta.ChunkX, delta.ChunkY, out Chunk2D? chunk) && chunk is not null;
                for (int k = 0; k < pending.Count; k++)
                {
                    while (delta.Props.TryGetRespawnTickByIndex(pending[k], out ulong due) && due <= until)
                    {
                        // Each step counts from when it was due, so the next one is not late by the whole night.
                        _ = this.TryProcessSingleRespawn(
                            delta, resident ? chunk : null, pending[k], delta.ChunkX * Chunk2D.Size, delta.ChunkY * Chunk2D.Size,
                            due, retryAt, rules, tickRate, isTileBlocked, isTileWatched, changedProps);
                    }
                }

                delta.Props.BringCloser(ticks, currentTick, pending);
                changedChunks.Add((delta.ChunkX, delta.ChunkY));
            }
        }
    }

    private int ProcessDeltaRespawns(
        ChunkDelta delta,
        ulong currentTick,
        ulong retryAt,
        PropRegrowthRules rules,
        int tickRate,
        Func<int, int, bool>? isTileBlocked,
        Func<int, int, int, bool>? isTileWatched,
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
        Func<int, int, int, bool>? isTileWatched,
        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)>? respawnedProps)
    {
        int lx = key & Chunk2D.SizeMask;
        int ly = key >> Chunk2D.SizeBits;
        int tx = baseTx + lx;
        int ty = baseTy + ly;
        TreeGrowth growth = delta.Props.GrowthAt(key);
        if (_taken.IsTaken(tx, ty) ||
            (isTileBlocked is not null && isTileBlocked(tx, ty)) ||
            (isTileWatched is not null && isTileWatched(tx, ty, rules.WatchedWithinTiles(growth.Stage))))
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
