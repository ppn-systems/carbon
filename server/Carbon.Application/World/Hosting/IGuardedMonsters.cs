// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Hosting;

/// <summary>Tells whether a monster guards a treasure, which belongs to its hunt alone. Call under the world lock.</summary>
internal interface IGuardedMonsters
{
    bool IsTreasureGuardLocked(ulong monsterNetworkId);
}
