// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Maps.Travel;

namespace Carbon.Application.World.FastTravel;

/// <summary>Where a balloon, or a journey that ends by one, puts a traveller down in this world (ADR-187 D7, D8).</summary>
internal sealed class BalloonArrivals(Lock gate, ChunkWorld2D chunkWorld, (int X, int Y)? dock)
{
    /// <summary>The farthest tile from the spawn the world's balloon is looked for.</summary>
    private const int SpawnBalloonSearch = 13;

    /// <summary>How many of the nearest free tiles beside the dock the travellers are spread over.</summary>
    private const int DockPlaces = 6;

    private readonly ArrivalSpot _spot = new(chunkWorld, chunkWorld.TileSize);
    private uint _docked;

    /// <summary>Gets the next place beside the dock, or the spawn in a world with no dock.</summary>
    public Vector2 AtDock()
    {
        lock (gate)
        {
            if (dock is not { } at)
            {
                return chunkWorld.SpawnWorldPosition;
            }

            Span<Vector2> free = stackalloc Vector2[DockPlaces];
            int count = 0;
            foreach ((int x, int y) in DockArrivalTiles.Around(at))
            {
                if (count < free.Length && _spot.TryStandOn(at.X, at.Y, x, y, out Vector2 position))
                {
                    free[count++] = position;
                }
            }

            return count == 0 ? chunkWorld.SpawnWorldPosition : free[(int)(_docked++ % (uint)count)];
        }
    }

    /// <summary>Gets the free place nearest to <paramref name="place"/>, itself included.</summary>
    public bool TryFindNearest(Vector2 place, out Vector2 position)
    {
        lock (gate)
        {
            int x = (int)MathF.Floor(place.X / chunkWorld.TileSize);
            int y = (int)MathF.Floor(place.Y / chunkWorld.TileSize);
            return _spot.TryStandOn(x, y, x, y, out position) || _spot.TryFind(x, y, out position);
        }
    }

    /// <summary>Gets a place beside the world's own balloon, or the spawn when it has none.</summary>
    public Vector2 AtSpawnBalloon()
    {
        lock (gate)
        {
            (int spawnX, int spawnY) = chunkWorld.SpawnTile;
            for (int dy = -SpawnBalloonSearch; dy <= SpawnBalloonSearch; dy++)
            {
                for (int dx = -SpawnBalloonSearch; dx <= SpawnBalloonSearch; dx++)
                {
                    if (chunkWorld.Buildings.TryGetStructure(spawnX + dx, spawnY + dy, out StructureTile tile) &&
                        tile.Type == StructureKind.AirshipBalloon &&
                        _spot.TryFind(spawnX + dx, spawnY + dy, out Vector2 position))
                    {
                        return position;
                    }
                }
            }

            return chunkWorld.SpawnWorldPosition;
        }
    }
}
