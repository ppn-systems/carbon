// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.Data.Stores.Progression;
using Carbon.Application.Persistence;
using Carbon.Application.World.Core.Persistence;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Tower;

/// <summary>
/// Each climber's progress in the tower, one book for the server: what is stored, and the best floors that were cleared
/// and wait to be. Its gate is a leaf.
/// </summary>
internal sealed class TowerLedger
{
    private readonly TowerStore _store;
    private readonly Lock _gate = new();
    private readonly ChangedRows<int> _unsaved;

    public TowerLedger(TowerStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _unsaved = new ChangedRows<int>(_gate);
    }

    /// <summary>Notes a cleared floor; the next save stores it.</summary>
    public void NoteTowerBest(Guid characterId, int floor)
    {
        lock (_gate)
        {
            _unsaved.Set(characterId, Math.Max(floor, this.GetUnsavedTowerBest(characterId)));
        }
    }

    /// <summary>Gets the best floor that is not stored yet, or 0.</summary>
    public int GetUnsavedTowerBest(Guid characterId) => _unsaved.TryGet(characterId, out int floor) ? floor : 0;

    /// <summary>Reads the character's progress, a floor that is not stored yet included.</summary>
    public async Task<TowerProgressRecord> LoadTowerProgressAsync(Guid characterId)
    {
        // Memory first: a save that ends while the row is read forgets the floor only after the store holds it.
        int unsaved = this.GetUnsavedTowerBest(characterId);
        TowerProgressRecord row = await _store.LoadAsync(characterId).ConfigureAwait(false);
        return row with { HighestFloor = Math.Max(row.HighestFloor, unsaved) };
    }

    /// <summary>Stores every floor that waits; one that fails is logged and tried again by the next call.</summary>
    public Task SaveTowerBestAsync(ILogger logger, CancellationToken ct) =>
        _unsaved.SaveAsync(_store.SaveHighestFloorAsync, ex => logger.StoreFailed(ex, "Tower progress"), ct);

    /// <summary>Marks a week's milestone claimed; false when it already is.</summary>
    public Task<bool> TryClaimAsync(Guid characterId, int week, int milestoneBit) => _store.TryClaimAsync(characterId, week, milestoneBit);

    /// <summary>Gives a claim back that was not paid.</summary>
    public Task ReleaseClaimAsync(Guid characterId, int week, int milestoneBit) => _store.ReleaseClaimAsync(characterId, week, milestoneBit);
}
