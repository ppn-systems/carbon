// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Treasure;
using Carbon.Economy.Trading;

namespace Carbon.Application.World.Persistence;

/// <summary>What one save collected under one lock, and what became of it on the way to the stores.</summary>
internal sealed class CollectedSave
{
    public required List<TraderSalesRecord> Sales { get; init; }

    public required TreasureHuntLedger.Batch Hunts { get; init; }

    /// <summary>Gets the chunks, characters, plots and paid boards.</summary>
    public required WorldPersistenceFlusher.FlushBatch Batch { get; init; }

    /// <summary>Gets the collected characters whose hunt is in this save and who owe an exchange.</summary>
    public required List<Guid> Traded { get; init; }

    /// <summary>Gets whether a hunt in this save is that of a character owed a save.</summary>
    public required bool OwedTravellerHunts { get; init; }

    /// <summary>
    /// Gets whether a hunt that is not saved holds back all bags and chunks: one of its characters exchanged something, or
    /// an owed traveller is among them, so the rows of the others are one with theirs.
    /// </summary>
    public bool HoldsAll => this.Traded.Count > 0 || this.OwedTravellerHunts;

    public bool HuntsFailed { get; set; }

    /// <summary>Gets or sets the owed records added to the batch by hand.</summary>
    public List<CharacterRecord> Owed { get; set; } = [];
}
