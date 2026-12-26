// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Treasure;
using Carbon.Economy.Trading;

namespace Carbon.Application.World.Persistence;

/// <summary>
/// Collects what a save writes, all of it under one lock: the save runs beside the tick, so a second lock would let a bag
/// hold a purchase whose trader sale was drained before it.
/// </summary>
internal sealed class SaveCollection(
    TraderSalesLedger sales, TreasureHuntLedger treasureLedger, BagsWithOwed bags, CharacterExchanges exchanges, OwedCharacters owed)
{
    /// <summary>Call under the world lock, in the world's save turn.</summary>
    public CollectedSave CollectLocked()
    {
        List<TraderSalesRecord> changedSales = sales.TakeChangedLocked();
        TreasureHuntLedger.Batch hunts = treasureLedger.CollectLocked();
        WorldPersistenceFlusher.FlushBatch batch = bags.CollectLocked();

        // Leavers included: a hunt that is not saved holds back a whole exchange.
        List<Guid> traded = [];
        foreach (CharacterRecord record in batch.Characters)
        {
            if (hunts.HasHuntOf(record.Id) && exchanges.OwesExchange(record.Id))
            {
                traded.Add(record.Id);
            }
        }

        // An owed traveller is not collected yet, but its chest and partner rows are in this batch.
        bool owedTravellerHunts = false;
        foreach (Guid id in owed.Ids)
        {
            owedTravellerHunts |= hunts.HasHuntOf(id);
        }

        return new CollectedSave
        {
            Sales = changedSales,
            Hunts = hunts,
            Batch = batch,
            Traded = traded,
            OwedTravellerHunts = owedTravellerHunts,
        };
    }
}
