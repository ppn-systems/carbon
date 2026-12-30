// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.Persistence.WorldState;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Application.World.Treasure;

namespace Carbon.Application.World.Persistence.Handover;

/// <summary>
/// Stores the day counts of rifts and the hunts of a save before its bags (ADR-088: a saved bag never runs ahead of its
/// hunt). A bag whose count or hunt is not stored stays behind with its plots, and when it is part of an exchange, all
/// bags and chunks do (ADR-059 D4).
/// </summary>
internal sealed class EarningsBeforeBags(
    Lock gate, TreasureHuntLedger treasureLedger, RiftProgressSaves? rift, CharacterSaveQueue queue, CharacterExchanges exchanges,
    WorldPersistenceFlusher flusher, ChunkRows chunks)
{
    /// <returns>Why the hunts were not stored, or null. A day count that is not stored is logged where it fails.</returns>
    public async Task<Exception?> SaveAsync(CollectedSave collected, CancellationToken ct)
    {
        if (rift is not null)
        {
            await rift.SaveAsync(ct).ConfigureAwait(false);
        }

        Exception? lost = null;
        try
        {
            await treasureLedger.SaveAsync(collected.Earnings.Hunts, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            lost = ex;
        }

        lock (gate)
        {
            this.HoldBackLocked(collected, huntsLost: lost is not null);
        }

        return lost;
    }

    private void HoldBackLocked(CollectedSave collected, bool huntsLost)
    {
        collected.Earnings.AddUnstored(collected.Unstored, huntsLost);
        if (collected.Unstored.Count == 0)
        {
            return;
        }

        HashSet<Guid> held = [];
        foreach (CharacterRecord deferred in WorldPersistenceFlusher.DeferUnstored(
            queue, exchanges, collected.Batch, collected.Unstored, collected.Traded, holdAll: collected.HoldsAll))
        {
            _ = held.Add(deferred.Id);
        }

        flusher.HoldBackPlotsLocked(collected.Batch, held);
        if (collected.HoldsAll)
        {
            chunks.HoldBackLocked(collected.Batch);
        }
    }
}
