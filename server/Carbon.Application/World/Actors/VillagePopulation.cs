// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Settlements;
using Carbon.Maps.Data;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Actors;

/// <summary>
/// Peoples the settlements as chunks come into play: per site, builds the village first, then gives it the villagers of
/// <see cref="SettlementCast"/>. Each site is populated once. Called only under the world lock.
/// </summary>
internal sealed class VillagePopulation
{
    private readonly ChunkWorld2D _chunkWorld;
    private readonly VillageSiteBuilder _sites;
    private readonly VillagerPlacer _placer;
    private readonly VillagerSpawner _spawner;
    private readonly float _tileSize;
    private readonly HashSet<long> _populatedChunks = new();
    private readonly HashSet<long> _populatedSites = new();

    public VillagePopulation(ChunkWorld2D chunkWorld, VillageSiteBuilder sites, VillagerPlacer placer, VillagerSpawner spawner, float tileSize)
    {
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _sites = sites ?? throw new ArgumentNullException(nameof(sites));
        _placer = placer ?? throw new ArgumentNullException(nameof(placer));
        _spawner = spawner ?? throw new ArgumentNullException(nameof(spawner));
        _tileSize = tileSize;

        // ALLOC-7: a chunk's entry ends with the chunk. When it streams in again, PopulateAround revisits it; the site sets
        // still hold every site populated or built, so nothing is spawned or built twice.
        _chunkWorld.Chunks.Evicted += this.OnChunkEvicted;
    }

    /// <summary>Gets the number of resident chunks already populated.</summary>
    public int PopulatedChunkCount => _populatedChunks.Count;

    /// <summary>Peoples the loaded chunks within <paramref name="radius"/> chunks of a position.</summary>
    public void PopulateAround(Vector2 worldCenter, int radius)
    {
        int centerCx = Chunk2D.ToChunkCoord((int)MathF.Floor(worldCenter.X / _tileSize));
        int centerCy = Chunk2D.ToChunkCoord((int)MathF.Floor(worldCenter.Y / _tileSize));

        for (int dy = -radius; dy <= radius; dy++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                int cx = centerCx + dx;
                int cy = centerCy + dy;
                long key = Chunk2D.PackKey(cx, cy);
                // Only a resident chunk is recorded: its eviction removes it again (ALLOC-7).
                if (!_chunkWorld.Chunks.TryGet(cx, cy, out Chunk2D? chunk) || chunk is null || !_populatedChunks.Add(key))
                {
                    continue;
                }

                _sites.EnsureBuilt(cx, cy);

                // Once per point of interest (a POI is listed by every chunk it reaches).
                for (int i = 0; i < chunk.PointsOfInterest.Count; i++)
                {
                    PointOfInterest poi = chunk.PointsOfInterest[i];
                    if (_populatedSites.Add(TileKey.Pack(poi.TileX, poi.TileY)))
                    {
                        this.Populate(in poi);
                    }
                }
            }
        }
    }

    private void OnChunkEvicted(long chunkKey) => _ = _populatedChunks.Remove(chunkKey);

    private void Populate(in PointOfInterest poi)
    {
        ReadOnlySpan<SettlementPost> cast = SettlementCast.Of(poi.Type);
        if (cast.IsEmpty)
        {
            return;
        }

        SettlementOrigin origin = new(poi.TileX, poi.TileY, (byte)VillageStyles.Of(poi.Type));

        // The keeper's tile, stood on or not: the posts beside the keeper are sought around it.
        _ = this.TryResolveBuildingPost(in poi, in cast[0], out int keeperX, out int keeperY, out _);
        foreach (ref readonly SettlementPost post in cast)
        {
            if (post.Place == PostPlace.BesideKeeper)
            {
                if (_placer.TryFindFreeBeside(keeperX, keeperY, out int bx, out int by))
                {
                    _ = _spawner.Spawn(in post, in origin, bx, by, post.Patrol);
                }
            }
            else if (this.TryResolveBuildingPost(in poi, in post, out int tx, out int ty, out float patrol) && _placer.IsStandable(tx, ty))
            {
                _ = _spawner.Spawn(in post, in origin, tx, ty, patrol);
            }
        }
    }

    // The NPC spot of the post's building, else its fallback; false when the village has neither.
    private bool TryResolveBuildingPost(in PointOfInterest poi, in SettlementPost post, out int tileX, out int tileY, out float patrol)
    {
        patrol = post.Patrol;
        if (_sites.TryFindNpcTile(in poi, post.Building, out tileX, out tileY))
        {
            return true;
        }

        if (post.Fallback is not { } fallback)
        {
            return false;
        }

        tileX = poi.TileX + fallback.X;
        tileY = poi.TileY + fallback.Y;
        patrol = fallback.Patrol;
        return true;
    }
}
