// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Economy.Trading;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;
using Carbon.Progression.Actors;

namespace Carbon.Application.World.Actors;

internal sealed partial class SettlementNpcSpawner
{
    /// <summary>
    /// Stands the wandering trader by the village well (ADR-089 D1). Returns 0 while the village's centre chunk is not
    /// resident or no tile beside the well is free. Call under the world lock.
    /// </summary>
    public ulong TrySpawnWanderer(in PointOfInterest poi, ulong traderKey, long departsAtUnixSeconds)
    {
        int cx = Chunk2D.ToChunkCoord(poi.TileX);
        int cy = Chunk2D.ToChunkCoord(poi.TileY);
        if (!_chunkWorld.TryGetChunk(cx, cy, out _))
        {
            return 0UL;
        }

        this.EnsureVillageBuilt(cx, cy);
        if (!this.TryFindAdjacentStandableTile(poi.TileX, poi.TileY, out int tx, out int ty))
        {
            return 0UL;
        }

        NpcArchetypeSpec spec = _npcs.GetSpec(WanderingTraderNpc.ArchetypeId);
        Vector2 home = this.TileCenter(tx, ty);
        return this.SpawnActor(new NpcActorProfile(
            EntityKind.Npc,
            spec.ArchetypeId,
            spec.Name,
            spec.Level,
            home,
            200f,
            40f,
            spec.Radius,
            0f,
            0U,
            0U,
            PatrolRadius: 6f,
            TraderProfileId: WanderingSchedule.ProfileId,
            TraderKey: traderKey,
            TraderStyle: StyleOf(poi.Type),
            DepartsAtUnixSeconds: departsAtUnixSeconds));
    }
}
