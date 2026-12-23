// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Progression.Actors;

namespace Carbon.Application.World.Actors;

internal sealed partial class SettlementNpcSpawner
{
    /// <summary>
    /// Stands the festival keeper at or beside a Skyhaven tile (ADR-109 D3). Returns 0 when no tile there is free.
    /// Call under the world lock.
    /// </summary>
    public ulong TrySpawnFestivalKeeper(int tileX, int tileY)
    {
        if (!this.TryFindAdjacentStandableTile(tileX, tileY, out int tx, out int ty))
        {
            return 0UL;
        }

        NpcArchetypeSpec spec = _npcs.GetSpec(WorldActorCatalog.FestivalKeeper);
        return this.SpawnActor(new NpcActorProfile(
            EntityKind.Npc,
            spec.ArchetypeId,
            spec.Name,
            spec.Level,
            this.TileCenter(tx, ty),
            200f,
            0f,
            spec.Radius,
            0f,
            0U,
            0U,
            PatrolRadius: 0f));
    }
}
