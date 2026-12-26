// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Tower;

namespace Carbon.Application.World.Death;

/// <summary>A fall in the tower or a rift is the arena's to settle, not a death (ADR-031). Call under the world lock.</summary>
internal sealed class ArenaFallen(TowerFates? tower, RiftService rift, bool isRiftWorld)
{
    /// <summary>Takes the fallen player when this world is an arena.</summary>
    public bool TryTake(PlayerState victim)
    {
        if (tower is not null)
        {
            tower.DieInTowerLocked(victim);
        }
        else if (isRiftWorld)
        {
            rift.DieInRiftLocked(victim);
        }

        return tower is not null || isRiftWorld;
    }
}
