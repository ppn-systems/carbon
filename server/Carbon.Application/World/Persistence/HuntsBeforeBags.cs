// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Treasure;

namespace Carbon.Application.World.Persistence;

/// <summary>
/// Stores the hunts of a save before its bags (ADR-088: a saved bag never runs ahead of its hunt). When they are not
/// stored, the bags they belong to stay behind with their plots, and when those are part of an exchange, all bags and
/// chunks do (ADR-059 D4).
/// </summary>
internal sealed class HuntsBeforeBags(
    Lock gate, TreasureHuntLedger treasureLedger, CharacterSaveQueue queue, CharacterExchanges exchanges, WorldPersistenceFlusher flusher)
{
    /// <returns>Why the hunts were not stored, or null.</returns>
    public async Task<Exception?> SaveAsync(CollectedSave collected, CancellationToken ct)
    {
        try
        {
            await treasureLedger.SaveAsync(collected.Hunts, ct).ConfigureAwait(false);
            return null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            lock (gate)
            {
                this.HoldBackLocked(collected);
            }

            return ex;
        }
    }

    private void HoldBackLocked(CollectedSave collected)
    {
        collected.HuntsFailed = true;
        HashSet<Guid> held = [];
        foreach (CharacterRecord deferred in WorldPersistenceFlusher.DeferUnsavedHunts(
            queue, exchanges, collected.Batch, collected.Hunts, collected.Traded, holdAll: collected.HoldsAll))
        {
            _ = held.Add(deferred.Id);
        }

        flusher.HoldBackPlotsLocked(collected.Batch, held);
        if (collected.HoldsAll)
        {
            flusher.HoldBackChunksLocked(collected.Batch);
        }
    }
}
