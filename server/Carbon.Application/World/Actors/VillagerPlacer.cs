// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Actors;

/// <summary>Finds where a villager can stand. Called only under the world lock.</summary>
internal sealed class VillagerPlacer
{
    private readonly ChunkWorld2D _chunkWorld;
    private readonly Dictionary<ulong, NpcActorProfile> _actors;
    private readonly float _tileSize;

    public VillagerPlacer(ChunkWorld2D chunkWorld, Dictionary<ulong, NpcActorProfile> actors, float tileSize)
    {
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _actors = actors ?? throw new ArgumentNullException(nameof(actors));
        _tileSize = tileSize;
    }

    /// <summary>Gets whether a villager can stand on a tile.</summary>
    public bool IsStandable(int tileX, int tileY)
    {
        MapTile tile = _chunkWorld.GetTileAtWorld(tileX, tileY);
        return !tile.IsSolid &&
            tile.Biome is not (BiomeKind.ShallowWater or BiomeKind.DeepOcean) &&
            !_chunkWorld.HasSolidPropAt(tileX, tileY) &&
            !_chunkWorld.Buildings.IsSolidAt(tileX, tileY);
    }

    /// <summary>Finds the first standable tile no actor lives on, two to five tiles around a tile.</summary>
    public bool TryFindFreeBeside(int centerTx, int centerTy, out int tx, out int ty)
    {
        for (int radius = 2; radius <= 5; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius)
                    {
                        continue;
                    }

                    int cx = centerTx + dx;
                    int cy = centerTy + dy;
                    if (this.IsStandable(cx, cy) && !this.IsTaken(cx, cy))
                    {
                        tx = cx;
                        ty = cy;
                        return true;
                    }
                }
            }
        }

        tx = 0;
        ty = 0;
        return false;
    }

    private bool IsTaken(int tileX, int tileY)
    {
        Vector2 center = new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
        foreach (NpcActorProfile existing in _actors.Values)
        {
            if (Vector2.DistanceSquared(existing.HomePos, center) < (_tileSize * _tileSize * 0.8f))
            {
                return true;
            }
        }

        return false;
    }
}
