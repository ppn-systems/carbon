// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Storage;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// The miner's caches the world has laid out, and the chests of the ruins below (ADR-227 D12), and which of them fill
/// again: empty since the crypt's refill time and nobody within thirty tiles (ADR-194 D5). Looked at once a second, under
/// the world lock.
/// </summary>
internal sealed class MinerCacheRefill(
    WorldTables tables,
    TimeProvider time,
    ChunkWorld2D chunkWorld,
    ChestContents chests,
    MinerCacheFill fill,
    PlayerRegistry players,
    WorldSimulation simulation)
{
    /// <summary>A cache does not fill while a player is this near, in tiles.</summary>
    public const float NobodyWithinTiles = 30f;

    // Never shrinks: one entry for each cache and ruin chest anyone has come near since the server started, a few thousand
    // after long exploring, looked through once a second.
    private readonly List<(int X, int Y)> _caches = [];
    private readonly HashSet<long> _known = [];

    /// <summary>Takes note of a cache, and fills it when the world has just laid it.</summary>
    public void OnCacheLocked(int tileX, int tileY, bool isNew)
    {
        if (_known.Add(TileKey.Pack(tileX, tileY)))
        {
            _caches.Add((tileX, tileY));
        }

        if (isNew)
        {
            fill.SeedLocked(tileX, tileY);
        }
    }

    /// <summary>Fills every cache that is due.</summary>
    public void StepLocked()
    {
        float hours = tables.Treasure?.Settings.CryptRefillHours ?? 0f;
        if (hours <= 0f || _caches.Count == 0)
        {
            return;
        }

        long due = time.GetUtcNow().ToUnixTimeMilliseconds() - (long)(hours * 3_600_000d);
        for (int i = 0; i < _caches.Count; i++)
        {
            (int x, int y) = _caches[i];
            if (chests.IsEmptySinceLocked(x, y, due) &&
                chunkWorld.Buildings.TryGetStructure(x, y, out StructureTile structure) &&
                structure.Type is StructureKind.MinerCache or StructureKind.OldChest &&
                !this.IsAnyoneNear(x, y))
            {
                fill.SeedLocked(x, y);
            }
        }
    }

    private bool IsAnyoneNear(int tileX, int tileY)
    {
        float tile = chunkWorld.TileSize;
        Vector2 cache = TileSpace.Middle(tileX, tileY, tile);
        float reach = NobodyWithinTiles * tile;
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            if (simulation.Entities.HasTransform(pair.Value.Entity) &&
                Vector2.DistanceSquared(simulation.Entities.GetTransform(pair.Value.Entity).Position, cache) <= reach * reach)
            {
                return true;
            }
        }

        return false;
    }
}
