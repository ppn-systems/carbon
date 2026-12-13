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

namespace Carbon.Maps.Streaming;

/// <summary>
/// Thread-safe natural prop damage, client state sync, regrowth/respawn processing, and sapling planting for
/// <see cref="ChunkWorld2D"/>.
/// </summary>
internal sealed class ChunkWorldPropMutator
{
    private readonly Lock _gate;
    private readonly ChunkDeltaStore _deltas;
    private readonly ChunkStreamer _streamer;
    private readonly BuildingGrid _buildings;
    private readonly ConstructionLedger _construction;
    private readonly float _tileSize;
    private readonly List<int> _respawnKeysScratch = [];

    public ChunkWorldPropMutator(
        Lock gate,
        ChunkDeltaStore deltas,
        ChunkStreamer streamer,
        BuildingGrid buildings,
        ConstructionLedger construction,
        float tileSize)
    {
        _gate = gate;
        _deltas = deltas;
        _streamer = streamer;
        _buildings = buildings;
        _construction = construction;
        _tileSize = tileSize;
    }

    public bool TryDamagePropAt(
        int worldTileX,
        int worldTileY,
        float damage,
        byte toolHarvestTier,
        ulong respawnAtTick,
        out MapProp updated)
    {
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        int lx = Chunk2D.ToLocalCoord(worldTileX);
        int ly = Chunk2D.ToLocalCoord(worldTileY);

        lock (_gate)
        {
            // TS-6: looked up under the lock, which eviction and recycling also take, so it is the chunk of (cx, cy).
            Chunk2D chunk = _streamer.GetOrCreate(cx, cy);
            int index = chunk.FindPropIndexAt(lx, ly);
            if (index < 0)
            {
                updated = default;
                return false;
            }

            MapProp current = chunk.Props[index];
            if (!current.Destructibility.IsDestructible || toolHarvestTier < current.Destructibility.HarvestTier)
            {
                updated = current;
                return false;
            }

            updated = current with { Destructibility = current.Destructibility.ApplyDamage(damage) };
            chunk.SetProp(index, updated);
            ChunkDelta delta = _deltas.GetOrAdd(cx, cy);
            TreeGrowth growth = delta.GrowthAt(ChunkDelta.ToLocalIndex(lx, ly));
            ulong at = respawnAtTick;
            if (growth.Stage != TreeGrowthStage.Mature && !updated.Destructibility.IsDestroyed && delta.TryGetRespawnTick(lx, ly, out ulong growsAt))
            {
                // A damaged stump or young tree keeps growing on schedule (ADR-040 D1).
                at = growsAt;
            }

            delta.SetPropState(lx, ly, updated.Destructibility, at, growth);
            return true;
        }
    }

    public bool TryGetPropAt(int worldTileX, int worldTileY, out MapProp prop)
    {
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        int lx = Chunk2D.ToLocalCoord(worldTileX);
        int ly = Chunk2D.ToLocalCoord(worldTileY);

        lock (_gate)
        {
            // TS-6: looked up under the lock, which eviction and recycling also take, so it is the chunk of (cx, cy).
            Chunk2D chunk = _streamer.GetOrCreate(cx, cy);
            int index = chunk.FindPropIndexAt(lx, ly);
            if (index < 0)
            {
                prop = default;
                return false;
            }

            prop = chunk.Props[index];
            return true;
        }
    }

    public bool TryPeekPropAt(int worldTileX, int worldTileY, out MapProp prop)
    {
        if (!this.HasActivePropAt(worldTileX, worldTileY))
        {
            prop = default;
            return false;
        }

        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        int lx = Chunk2D.ToLocalCoord(worldTileX);
        int ly = Chunk2D.ToLocalCoord(worldTileY);

        lock (_gate)
        {
            if (!_streamer.TryGet(cx, cy, out Chunk2D? chunk) || chunk is null)
            {
                prop = default;
                return false;
            }

            int idx = chunk.FindPropIndexAt(lx, ly);
            if (idx < 0)
            {
                prop = default;
                return false;
            }

            MapProp candidate = chunk.Props[idx];
            if (candidate.Destructibility.IsDestroyed)
            {
                prop = default;
                return false;
            }

            prop = candidate;
            return true;
        }
    }

    public bool TrySetPropStateAt(
        int worldTileX,
        int worldTileY,
        float currentDurability,
        bool isDestroyed,
        TreeGrowthStage stage,
        out MapProp previous,
        out MapProp updated)
    {
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        int lx = Chunk2D.ToLocalCoord(worldTileX);
        int ly = Chunk2D.ToLocalCoord(worldTileY);

        lock (_gate)
        {
            // TS-6: looked up under the lock, which eviction and recycling also take, so it is the chunk of (cx, cy).
            Chunk2D chunk = _streamer.GetOrCreate(cx, cy);
            int index = chunk.FindPropIndexAt(lx, ly);
            if (index < 0)
            {
                if (isDestroyed ||
                    !float.IsFinite(currentDurability) ||
                    currentDurability <= 0f ||
                    stage == TreeGrowthStage.Stump ||
                    !BiomePropTables.TryGetPlantedTree(chunk.GetTile(lx, ly).Biome, out PropRule tree))
                {
                    previous = default;
                    updated = default;
                    return false;
                }

                float spawnMaxDur = stage == TreeGrowthStage.Mature
                    ? MathF.Max(MapProp.BaselineDestructibility(tree.Type).MaxDurability, MathF.Max(1f, currentDurability))
                    : MathF.Max(1f, currentDurability);
                PropDestructibility spawnBasis = stage == TreeGrowthStage.Sapling
                    ? PropDestructibility.Create(spawnMaxDur, 0)
                    : MapProp.BaselineDestructibility(tree.Type) with { MaxDurability = spawnMaxDur };
                float spawnClamped = Math.Clamp(currentDurability, 0f, spawnMaxDur);
                PropDestructibility spawnState = spawnBasis with
                {
                    CurrentDurability = spawnClamped,
                    IsDestroyed = false,
                };
                updated = BiomePropTables.CreatePlantedTree(tree.Type, lx, ly, worldTileX, worldTileY, _tileSize) with
                {
                    Destructibility = spawnState,
                    GrowthStage = stage,
                };
                previous = default;
                chunk.AddProp(updated);
                ChunkDelta createdDelta = _deltas.GetOrAdd(cx, cy);
                createdDelta.SetPlanted(lx, ly, tree.Type);
                createdDelta.SetPropState(lx, ly, spawnState, 0UL, stage == TreeGrowthStage.Mature ? default : new TreeGrowth(stage, tree.Type));
                return true;
            }

            previous = chunk.Props[index];
            PropDestructibility basis = previous.Destructibility;
            if (stage != previous.GrowthStage)
            {
                // A new stage has its own durability scale and harvest tier (stump/sapling: 0; young/mature: baseline tree tier).
                byte stageTier = stage is TreeGrowthStage.Stump or TreeGrowthStage.Sapling
                    ? (byte)0
                    : MapProp.BaselineDestructibility(previous.Type).HarvestTier;
                float stageMax = stage == TreeGrowthStage.Mature
                    ? MathF.Max(MapProp.BaselineDestructibility(previous.Type).MaxDurability, MathF.Max(1f, currentDurability))
                    : MathF.Max(1f, currentDurability);
                basis = basis with { MaxDurability = stageMax, HarvestTier = stageTier };
            }

            float maxDur = MathF.Max(1f, basis.MaxDurability);
            float clamped = isDestroyed ? 0f : Math.Clamp(currentDurability, 0f, maxDur);
            PropDestructibility nextState = basis with
            {
                CurrentDurability = clamped,
                IsDestroyed = isDestroyed || clamped <= 0f,
            };

            updated = previous with { Destructibility = nextState, GrowthStage = stage };
            chunk.SetProp(index, updated);
            _deltas.GetOrAdd(cx, cy).SetPropState(lx, ly, nextState, 0UL, stage == TreeGrowthStage.Mature ? default : new TreeGrowth(stage, previous.Type));
            return true;
        }
    }

    public int ProcessPropRespawns(
        ulong currentTick,
        PropRegrowthRules? rules,
        int tickRate,
        Func<int, int, bool>? isTileBlocked,
        Func<int, int, bool>? isTileWatched,
        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)>? respawnedProps)
    {
        int respawned = 0;
        ulong retryAt = currentTick + (rules?.BlockedRetryTicks(tickRate) ?? 1UL);
        lock (_gate)
        {
            ReadOnlySpan<ChunkDelta> all = _deltas.All;
            for (int i = 0; i < all.Length; i++)
            {
                ChunkDelta delta = all[i];
                if (delta.PendingRespawnCount == 0)
                {
                    continue;
                }

                respawned += this.ProcessDeltaRespawns(delta, currentTick, retryAt, rules, tickRate, isTileBlocked, isTileWatched, respawnedProps);
            }

            _respawnKeysScratch.Clear();
        }

        return respawned;
    }

    public bool TrySetTreeStageAt(int worldTileX, int worldTileY, TreeGrowthStage stage, PropDestructibility state, ulong nextStageTick, out MapProp updated)
    {
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        int lx = Chunk2D.ToLocalCoord(worldTileX);
        int ly = Chunk2D.ToLocalCoord(worldTileY);
        lock (_gate)
        {
            // TS-6: looked up under the lock, which eviction and recycling also take, so it is the chunk of (cx, cy).
            Chunk2D chunk = _streamer.GetOrCreate(cx, cy);
            int index = chunk.FindPropIndexAt(lx, ly);
            if (index < 0 || !MapProp.IsTree(chunk.Props[index].Type))
            {
                updated = default;
                return false;
            }

            updated = chunk.Props[index] with { Destructibility = state, GrowthStage = stage };
            chunk.SetProp(index, updated);
            _deltas.GetOrAdd(cx, cy).SetPropState(lx, ly, state, nextStageTick, new TreeGrowth(stage, updated.Type));
            return true;
        }
    }

    public PlantOutcome TryPlantTree(int worldTileX, int worldTileY, PropRegrowthRules rules, ulong currentTick, int tickRate, out MapProp planted)
    {
        ArgumentNullException.ThrowIfNull(rules);
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        int lx = Chunk2D.ToLocalCoord(worldTileX);
        int ly = Chunk2D.ToLocalCoord(worldTileY);
        lock (_gate)
        {
            // TS-6: looked up under the lock, which eviction and recycling also take, so it is the chunk of (cx, cy).
            Chunk2D chunk = _streamer.GetOrCreate(cx, cy);
            planted = default;
            MapTile tile = chunk.GetTile(lx, ly);
            // Water biomes grow no trees, so the biome check also refuses water.
            if (tile.IsSolid ||
                !BiomePropTables.TryGetPlantedTree(tile.Biome, out PropRule tree))
            {
                return PlantOutcome.UnsuitableGround;
            }

            if ((_buildings.TryGetStructure(worldTileX, worldTileY, out StructureTile structure) && structure.IsOccupied) ||
                _construction.IsReserved(worldTileX, worldTileY))
            {
                return PlantOutcome.Occupied;
            }

            PropDestructibility sapling = rules.Trees.StateOf(tree.Type, TreeGrowthStage.Sapling);
            ulong growsAt = currentTick + rules.Trees.StageTicks(TreeGrowthStage.Sapling, tickRate);
            ChunkDelta delta = _deltas.GetOrAdd(cx, cy);
            int index = chunk.FindPropIndexAt(lx, ly);
            if (index >= 0)
            {
                MapProp existing = chunk.Props[index];
                // A tree cleared at a growing stage (a dug-up stump, a cut sapling or young tree) left the tile free.
                bool cleared = MapProp.IsTree(existing.Type) && existing.Destructibility.IsDestroyed && existing.GrowthStage != TreeGrowthStage.Mature;
                if (!cleared)
                {
                    return PlantOutcome.Occupied;
                }

                sapling = rules.Trees.StateOf(existing.Type, TreeGrowthStage.Sapling);
                planted = existing with { Destructibility = sapling, GrowthStage = TreeGrowthStage.Sapling };
                chunk.SetProp(index, planted);
            }
            else
            {
                planted = BiomePropTables.CreatePlantedTree(tree.Type, lx, ly, worldTileX, worldTileY, _tileSize) with
                {
                    Destructibility = sapling,
                    GrowthStage = TreeGrowthStage.Sapling,
                };
                chunk.AddProp(planted);
                delta.SetPlanted(lx, ly, tree.Type);
            }

            delta.SetPropState(lx, ly, sapling, growsAt, new TreeGrowth(TreeGrowthStage.Sapling, planted.Type));
            return PlantOutcome.Planted;
        }
    }

    public bool HasGrowingTreeAt(int worldTileX, int worldTileY) =>
        this.TryGetPropAt(worldTileX, worldTileY, out MapProp prop) &&
        !prop.Destructibility.IsDestroyed &&
        prop.GrowthStage is TreeGrowthStage.Stump or TreeGrowthStage.Sapling;

    public bool HasSolidPropAt(int worldTileX, int worldTileY)
    {
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        if (!_streamer.TryGet(cx, cy, out Chunk2D? chunk) || chunk is null)
        {
            return false;
        }

        return chunk.HasSolidPropAt(Chunk2D.ToLocalCoord(worldTileX), Chunk2D.ToLocalCoord(worldTileY));
    }

    public bool HasActivePropAt(int worldTileX, int worldTileY)
    {
        int cx = Chunk2D.ToChunkCoord(worldTileX);
        int cy = Chunk2D.ToChunkCoord(worldTileY);
        if (!_streamer.TryGet(cx, cy, out Chunk2D? chunk) || chunk is null)
        {
            return false;
        }

        return chunk.HasActivePropAt(Chunk2D.ToLocalCoord(worldTileX), Chunk2D.ToLocalCoord(worldTileY));
    }

    private int ProcessDeltaRespawns(
        ChunkDelta delta,
        ulong currentTick,
        ulong retryAt,
        PropRegrowthRules? rules,
        int tickRate,
        Func<int, int, bool>? isTileBlocked,
        Func<int, int, bool>? isTileWatched,
        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)>? respawnedProps)
    {
        _respawnKeysScratch.Clear();
        if (delta.CollectDueRespawns(currentTick, _respawnKeysScratch) == 0)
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
        PropRegrowthRules? rules,
        int tickRate,
        Func<int, int, bool>? isTileBlocked,
        Func<int, int, bool>? isTileWatched,
        List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)>? respawnedProps)
    {
        int lx = key & Chunk2D.SizeMask;
        int ly = key >> Chunk2D.SizeBits;
        int tx = baseTx + lx;
        int ty = baseTy + ly;
        TreeGrowth growth = delta.GrowthAt(key);
        if ((_buildings.TryGetStructure(tx, ty, out StructureTile structure) && structure.IsOccupied) ||
            _construction.IsReserved(tx, ty) ||
            (isTileBlocked is not null && isTileBlocked(tx, ty)) ||
            (growth.Stage != TreeGrowthStage.Mature && isTileWatched is not null && isTileWatched(tx, ty)))
        {
            delta.DeferRespawn(key, retryAt);
            return false;
        }

        int pIdx = chunk is not null ? chunk.FindPropIndexAt(lx, ly) : -1;
        TreeGrowthStage next = TreeGrowthRules.NextStage(growth.Stage);
        if (growth.Stage != TreeGrowthStage.Mature && next != TreeGrowthStage.Mature && rules is not null)
        {
            // One stage further: the delta keeps the tree type, so this works while the chunk is not loaded.
            PropDestructibility grown = rules.Trees.StateOf(growth.Type, next);
            delta.SetPropState(lx, ly, grown, currentTick + rules.Trees.StageTicks(next, tickRate), new TreeGrowth(next, growth.Type));
            if (pIdx >= 0)
            {
                chunk!.SetProp(pIdx, chunk.Props[pIdx] with { Destructibility = grown, GrowthStage = next });
            }

            respawnedProps?.Add((tx, ty, delta.Revision, grown.CurrentDurability, next));
            return true;
        }

        if (!delta.CompleteRespawn(key))
        {
            return false;
        }

        float durability = growth.Stage != TreeGrowthStage.Mature ? MapProp.BaselineDestructibility(growth.Type).MaxDurability : 100f;
        if (pIdx >= 0)
        {
            MapProp prop = chunk!.Props[pIdx];
            PropDestructibility baseline = MapProp.BaselineDestructibility(prop.Type);
            durability = baseline.MaxDurability;
            chunk.SetProp(pIdx, prop with { Destructibility = baseline, GrowthStage = TreeGrowthStage.Mature });
        }

        respawnedProps?.Add((tx, ty, delta.Revision, durability, TreeGrowthStage.Mature));
        return true;
    }
}
