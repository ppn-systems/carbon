// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Villages;
using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Actors;

/// <summary>
/// Builds the real buildings of a village (<see cref="VillageMaterializer"/>, ADR-025), once per site, and knows where the
/// NPC spot of each is. Called only under the world lock.
/// </summary>
internal sealed class VillageSiteBuilder
{
    private readonly ChunkWorld2D _chunkWorld;
    private readonly VillageMaterializer? _villages;
    private readonly ISet<long>? _dirtyChunks;
    private readonly Func<int, int, VillageBuildingRole, int, int, int, bool>? _onVillageChestPlaced;
    private readonly HashSet<long> _builtSites = new();

    public VillageSiteBuilder(
        ChunkWorld2D chunkWorld,
        VillageMaterializer? villages,
        ISet<long>? dirtyChunks = null,
        Func<int, int, VillageBuildingRole, int, int, int, bool>? onVillageChestPlaced = null)
    {
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _villages = villages;
        _dirtyChunks = dirtyChunks;
        _onVillageChestPlaced = onVillageChestPlaced;
    }

    /// <summary>
    /// Builds the village of the site owning a chunk, once per site. Called before a chunk's delta is served and when
    /// chunks come into play, so no client ever sees a village chunk before its buildings exist.
    /// </summary>
    /// <param name="chunkX">Chunk X.</param>
    /// <param name="chunkY">Chunk Y.</param>
    public void EnsureBuilt(int chunkX, int chunkY)
    {
        if (_villages is null)
        {
            return;
        }

        (int sx, int sy) = VillageMaterializer.SiteOfChunk(chunkX, chunkY);
        if (_builtSites.Add(Chunk2D.PackKey(sx, sy)))
        {
            int seededInSite = 0;
            _ = _villages.Materialize(
                sx,
                sy,
                _dirtyChunks,
                _onVillageChestPlaced is null
                    ? null
                    : (tx, ty, role) =>
                    {
                        if (_onVillageChestPlaced(tx, ty, role, sx, sy, seededInSite))
                        {
                            seededInSite++;
                        }
                    });
        }
    }

    /// <summary>Builds the village centred on a tile, if its centre chunk is loaded.</summary>
    /// <returns>Whether the chunk is loaded.</returns>
    public bool TryEnsureBuiltAt(int tileX, int tileY)
    {
        int cx = Chunk2D.ToChunkCoord(tileX);
        int cy = Chunk2D.ToChunkCoord(tileY);
        if (!_chunkWorld.Chunks.TryGet(cx, cy, out _))
        {
            return false;
        }

        this.EnsureBuilt(cx, cy);
        return true;
    }

    /// <summary>Finds the NPC spot of the first plot with <paramref name="role"/> in the village of <paramref name="poi"/>.</summary>
    public bool TryFindNpcTile(in PointOfInterest poi, VillageBuildingRole role, out int tileX, out int tileY)
    {
        tileX = 0;
        tileY = 0;
        if (_villages is null)
        {
            return false;
        }

        (int sx, int sy) = VillageMaterializer.SiteOfChunk(Chunk2D.ToChunkCoord(poi.TileX), Chunk2D.ToChunkCoord(poi.TileY));
        ReadOnlySpan<VillagePlot> plots = _villages.PlotsOf(sx, sy);
        for (int i = 0; i < plots.Length; i++)
        {
            if (plots[i].Role == role && VillageBlueprint.TryGetNpcTile(plots[i], out tileX, out tileY))
            {
                return true;
            }
        }

        return false;
    }
}
