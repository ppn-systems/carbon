// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Shrines;

/// <summary>What a finished prayer gives: one blessing by the biome of the shrine. Call under the world lock.</summary>
internal sealed class ShrineBlessing(ShrineRules rules, ShrineNews news, ChunkWorld2D chunkWorld, StatusEffectService statusEffects)
{
    public void BlessLocked(PlayerState state, in ShrinePrayer prayer)
    {
        // The day may have turned, or the shrine been built over, during the prayer.
        if (rules.Check(state, prayer.TileX, prayer.TileY) != OpStatus.Ok)
        {
            news.QueueStatusLocked(state, ShrinePhase.Interrupted);
            return;
        }

        string key = ShrineBlessings.ForBiome(chunkWorld.Chunks.LoadTile(prayer.TileX, prayer.TileY).Biome);
        if (!statusEffects.Catalog.TryGetByKey(key, out _))
        {
            news.QueueStatusLocked(state, ShrinePhase.Interrupted);
            return;
        }

        foreach (string other in ShrineBlessings.All)
        {
            _ = statusEffects.RemoveByKey(state.Entity, other);
        }

        _ = statusEffects.Apply(state.Entity, key, StatusSource.None);
        rules.Record(state, prayer.TileX, prayer.TileY);
        news.QueueStatusLocked(state, ShrinePhase.Blessed);
    }
}
