// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Settlements;
using System;

namespace Carbon.Application.World.Actors;

/// <summary>
/// Fills and empties a post that stands on a tile of its own (a Skyhaven villager, the festival keeper, the wandering
/// trader). Called only under the world lock.
/// </summary>
internal sealed class VillagerStaffing
{
    private readonly VillagerPlacer _placer;
    private readonly VillagerSpawner _spawner;

    public VillagerStaffing(VillagerPlacer placer, VillagerSpawner spawner)
    {
        _placer = placer ?? throw new ArgumentNullException(nameof(placer));
        _spawner = spawner ?? throw new ArgumentNullException(nameof(spawner));
    }

    /// <summary>Spawns the villager of a post, or returns 0 when no tile beside it is free.</summary>
    public ulong TryFill(in SettlementPost post, in SettlementOrigin origin, long departsAtUnixSeconds = 0L)
    {
        int tileX = origin.TileX + post.TileX;
        int tileY = origin.TileY + post.TileY;
        if (post.Place == PostPlace.BesideTile && !_placer.TryFindFreeBeside(tileX, tileY, out tileX, out tileY))
        {
            return 0UL;
        }

        return _spawner.Spawn(in post, in origin, tileX, tileY, post.Patrol, departsAtUnixSeconds);
    }

    /// <summary>Takes the villager of a post out of the world.</summary>
    public void Dismiss(ulong networkId) => _spawner.Despawn(networkId);
}
