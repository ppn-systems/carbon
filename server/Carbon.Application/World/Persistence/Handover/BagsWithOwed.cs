// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Core;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Persistence.Handover;

/// <summary>
/// The bags of a save, those of characters owed one included, with the chunks, plots and paid boards they are written
/// with in one commit. The owed characters have left the world, so their records are added by hand. A batch collected
/// here is ended here.
/// </summary>
internal sealed class BagsWithOwed(
    PlayerRegistry players, CharacterSaveQueue queue, WorldPersistenceFlusher flusher, OwedCharacters owed, IWorldClock clock)
{
    /// <summary>Call under the world lock.</summary>
    public WorldPersistenceFlusher.FlushBatch CollectLocked()
    {
        // A record left by a save that failed after its character moved on is older than the owed one.
        foreach (Guid id in owed.Ids)
        {
            if (players.FindByCharacter(id) is null)
            {
                _ = queue.Discard(id);
            }
        }

        WorldPersistenceFlusher.FlushBatch batch = flusher.CollectLocked(queue, players.Everyone.Values, clock.CurrentTick);
        owed.Cover(batch);
        owed.PlotsSaving = batch.Farm is not null;
        return batch;
    }

    /// <summary>Call under the world lock, once the hunts and day counts are stored or held back.</summary>
    public void AddOwedLocked(CollectedSave collected) =>
        collected.Owed = owed.AddTo(collected.Batch, collected.Unstored, collected.HoldsAll);

    public Task SaveAsync(CollectedSave collected, CancellationToken ct) => flusher.SaveAsync(collected.Batch, ct);

    /// <summary>
    /// Ends the batch, however far the save came: written rows are released, all others are as unsaved as before. Call
    /// under the world lock.
    /// </summary>
    public void EndLocked(CollectedSave collected)
    {
        owed.Settle(collected.Batch);

        // The owed records stay owed if this failed; they were never marked in flight here.
        foreach (CharacterRecord record in collected.Owed)
        {
            _ = collected.Batch.Characters.Remove(record);
        }

        owed.PlotsSaving = false;
        flusher.CompleteLocked(queue, collected.Batch);
    }
}
