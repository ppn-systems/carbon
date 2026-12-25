// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Tower;

/// <summary>
/// Each climber's highest cleared floor: what is stored, and what was cleared here and waits to be. Reads and saves take
/// the world lock themselves.
/// </summary>
internal sealed class TowerBests(Lock gate, ITowerStore? store, ILogger logger)
{
    private readonly Dictionary<Guid, int> _unsaved = new();

    /// <summary>Gets whether the world keeps tower progress at all.</summary>
    public bool HasStore => store is not null;

    /// <summary>Notes a cleared floor. Call under the world lock.</summary>
    public void NoteLocked(Guid characterId, int floor) =>
        _unsaved[characterId] = Math.Max(floor, _unsaved.GetValueOrDefault(characterId));

    public int Unsaved(Guid characterId)
    {
        lock (gate)
        {
            return _unsaved.GetValueOrDefault(characterId);
        }
    }

    /// <summary>Loads the character's progress, including a floor cleared here that is not stored yet.</summary>
    public async Task<TowerProgressRecord> LoadAsync(Guid characterId, int unsavedBest)
    {
        TowerProgressRecord row = await store!.LoadAsync(characterId).ConfigureAwait(false);
        return row with { HighestFloor = Math.Max(row.HighestFloor, unsavedBest) };
    }

    public async Task SaveAsync(CancellationToken ct)
    {
        if (store is null)
        {
            return;
        }

        KeyValuePair<Guid, int>[] rows;
        lock (gate)
        {
            if (_unsaved.Count == 0)
            {
                return;
            }

            rows = [.. _unsaved];
        }

        foreach ((Guid characterId, int floor) in rows)
        {
            try
            {
                await store.SaveHighestFloorAsync(characterId, floor, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Kept in memory; the next flush tries again.
                if (logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning(ex, "Tower progress was not saved.");
                }

                continue;
            }

            lock (gate)
            {
                if (_unsaved.GetValueOrDefault(characterId) == floor)
                {
                    _ = _unsaved.Remove(characterId);
                }
            }
        }
    }
}
