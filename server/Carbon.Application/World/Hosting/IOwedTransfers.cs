// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Treasure;

namespace Carbon.Application.World.Hosting;

/// <summary>
/// The characters that left before a save could write them with their plots, and take part in the world's save until it
/// has. Call under the world lock.
/// </summary>
internal interface IOwedTransfers
{
    /// <summary>Drops pending records that are older than the owed ones.</summary>
    void DiscardStaleLocked();

    /// <summary>Notes whether farm plots are being written.</summary>
    void PlotsInFlight(bool inFlight);

    /// <summary>Adds the owed records to the batch and returns the added ones.</summary>
    List<CharacterRecord> AddOwedLocked(
        WorldPersistenceFlusher.FlushBatch batch, TreasureHuntLedger.Batch hunts, bool huntsFailed, bool traded);

    /// <summary>Frees the owed characters that the saved batch wrote.</summary>
    void SettleOwedLocked(WorldPersistenceFlusher.FlushBatch batch);
}
