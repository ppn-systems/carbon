// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Treasure;
using Carbon.Economy.Trading;

namespace Carbon.Application.World.Persistence;

/// <summary>What one save collected under one lock, and what became of it on the way to the stores.</summary>
internal sealed class CollectedSave
{
    public required List<TraderSalesRecord> Sales { get; init; }

    public required UnstoredEarnings.Collected Earnings { get; init; }

    /// <summary>Gets the chunks, characters, plots and paid boards.</summary>
    public required WorldPersistenceFlusher.FlushBatch Batch { get; init; }

    /// <summary>Gets the collected characters whose earnings wait in this save and who owe an exchange.</summary>
    public required List<Guid> Traded { get; init; }

    /// <summary>Gets the characters owed a save whose earnings wait in this save.</summary>
    public required List<Guid> OwedTravellers { get; init; }

    /// <summary>Gets the characters whose earnings were not stored.</summary>
    public HashSet<Guid> Unstored { get; } = [];

    /// <summary>
    /// Gets whether what is not stored holds back all bags and chunks: one of its characters exchanged something, or an
    /// owed traveller is among them, so the rows of the others are one with theirs.
    /// </summary>
    public bool HoldsAll => this.Traded.Exists(this.Unstored.Contains) || this.OwedTravellers.Exists(this.Unstored.Contains);

    /// <summary>Call once the hunts and counts were tried, under the world lock.</summary>
    public void NoteUnstored(bool huntsLost, RiftProgressSaves? rift)
    {
        foreach (TreasureHuntLedger.Write write in this.Earnings.Hunts.Writes)
        {
            if (huntsLost && write.Record is not null)
            {
                _ = this.Unstored.Add(write.CharacterId);
            }
        }

        foreach (Guid id in this.Earnings.Rifts)
        {
            if (rift?.IsUnsaved(id) == true)
            {
                _ = this.Unstored.Add(id);
            }
        }
    }

    /// <summary>Gets or sets the owed records added to the batch by hand.</summary>
    public List<CharacterRecord> Owed { get; set; } = [];
}
