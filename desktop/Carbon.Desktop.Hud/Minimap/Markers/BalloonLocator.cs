// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;

namespace Carbon.Desktop.Hud.Minimap.Markers;

/// <summary>
/// Finds the airship balloon, the way between Skyhaven and the Overworld (ADR-050), so the maps can mark it. Skyhaven's
/// stands where the hand-crafted map puts it; the Overworld's is materialized near spawn. A found tile is kept per
/// world; a miss is looked up again after a second, not every frame.
/// </summary>
internal sealed class BalloonLocator(Func<long>? milliseconds = null)
{
    /// <summary>The farthest ring around spawn the Overworld balloon is placed on (<c>SkyhavenLayout</c>).</summary>
    private const int BalloonSearchTiles = 12;

    private const long RetryMilliseconds = 1000;

    private readonly Func<long> _milliseconds = milliseconds ?? (static () => Environment.TickCount64);
    private ChunkWorld2D? _world;
    private long _retryAt;
    private (int X, int Y)? _tile;

    /// <summary>Gets the balloon's tile in <paramref name="world"/>, or <see langword="null"/> when it has none.</summary>
    public (int X, int Y)? Find(ChunkWorld2D? world)
    {
        if (world is null)
        {
            return null;
        }

        long now = _milliseconds();
        if (ReferenceEquals(world, _world) && (_tile is not null || now < _retryAt))
        {
            return _tile;
        }

        _retryAt = now + RetryMilliseconds;

        _world = world;
        _tile = world.Generator switch
        {
            SkyhavenGenerator => FindInSkyhaven(),
            ProceduralWorldGenerator => FindNearSpawn(world),
            _ => null,
        };
        return _tile;
    }

    private static (int X, int Y)? FindInSkyhaven()
    {
        IReadOnlyList<HandCraftedStructurePlacement> placements = HandCraftedMapCatalog.Skyhaven.Structures;
        for (int i = 0; i < placements.Count; i++)
        {
            if (placements[i].Type == StructureKind.AirshipBalloon)
            {
                return (placements[i].TileX, placements[i].TileY);
            }
        }

        return null;
    }

    private static (int X, int Y)? FindNearSpawn(ChunkWorld2D world)
    {
        (int sx, int sy) = world.SpawnTile;
        for (int y = sy - BalloonSearchTiles; y <= sy + BalloonSearchTiles; y++)
        {
            for (int x = sx - BalloonSearchTiles; x <= sx + BalloonSearchTiles; x++)
            {
                if (world.Buildings.TryGetStructure(x, y, out StructureTile structure) && structure.Type == StructureKind.AirshipBalloon)
                {
                    return (x, y);
                }
            }
        }

        return null;
    }
}
