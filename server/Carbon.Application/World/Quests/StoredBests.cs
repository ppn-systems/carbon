// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Application.Persistence;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Tower;
using Carbon.Progression.Quests;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Quests;

/// <summary>The bests of one world on its own: its tower floors and its rift tiers.</summary>
internal sealed class StoredBests(TowerBests tower, RiftLedger? rifts, ILogger logger) : IStoredBests
{
    /// <inheritdoc/>
    public async Task<int> ReadBestAsync(QuestGoalKind kind, Guid characterId)
    {
        try
        {
            if (kind == QuestGoalKind.TowerFloor)
            {
                return tower.HasStore
                    ? (await tower.LoadAsync(characterId, tower.Unsaved(characterId)).ConfigureAwait(false)).HighestFloor
                    : 0;
            }

            if (rifts is null)
            {
                return 0;
            }

            await rifts.LoadAsync(characterId).ConfigureAwait(false);
            return rifts.Get(characterId).BestTier;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The next entry reads again, and clearing the floor or tier reports it anyway.
            logger.StoreFailed(ex, "Quest best");
            return 0;
        }
    }
}
