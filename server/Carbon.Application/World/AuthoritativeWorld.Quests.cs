// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Application.Persistence;
using Carbon.Application.World.Quests;
using Carbon.Progression.Quests;

namespace Carbon.Application.World;

/// <summary>The bests this world's own tower and rift services hold (ADR-121 D2).</summary>
public sealed partial class AuthoritativeWorld : IStoredBests
{
    /// <summary>Sets where quests read the best floor and tier; a world alone asks itself.</summary>
    internal IStoredBests StoredBests
    {
        set => _questService.Bests = value;
    }

    async Task<int> IStoredBests.ReadBestAsync(QuestGoalKind kind, Guid characterId)
    {
        try
        {
            if (kind == QuestGoalKind.TowerFloor)
            {
                return _tower.HasStore
                    ? (await _tower.LoadTowerProgressAsync(characterId, _tower.GetUnsavedTowerBest(characterId)).ConfigureAwait(false)).HighestFloor
                    : 0;
            }

            if (_rift.RiftLedger is not { } ledger)
            {
                return 0;
            }

            await ledger.LoadAsync(characterId).ConfigureAwait(false);
            return ledger.Get(characterId).BestTier;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The next entry reads again, and clearing the floor or tier reports it anyway.
            _logger.StoreFailed(ex, "Quest best");
            return 0;
        }
    }
}
