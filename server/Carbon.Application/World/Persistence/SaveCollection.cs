// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.Persistence.Handover;
using Carbon.Economy.Trading;

namespace Carbon.Application.World.Persistence;

/// <summary>
/// Collects what a save writes, all of it under one lock: the save runs beside the tick, so a second lock would let a bag
/// hold a purchase whose trader sale was drained before it.
/// </summary>
internal sealed class SaveCollection(
    TraderSalesLedger sales, UnstoredEarnings unstored, BagsWithOwed bags, CharacterExchanges exchanges, OwedCharacters owed)
{
    /// <summary>Call under the world lock, in the world's save turn.</summary>
    public CollectedSave CollectLocked()
    {
        List<TraderSalesRecord> changedSales = sales.TakeChangedLocked();
        UnstoredEarnings.Collected earnings = unstored.CollectLocked();
        WorldPersistenceFlusher.FlushBatch batch = bags.CollectLocked();

        // Leavers included: what is not stored holds back a whole exchange.
        List<Guid> traded = [];
        foreach (CharacterRecord record in batch.Characters)
        {
            if (earnings.Has(record.Id) && exchanges.OwesExchange(record.Id))
            {
                traded.Add(record.Id);
            }
        }

        // An owed traveller is not collected yet, but its chest and partner rows are in this batch.
        List<Guid> travellers = [];
        foreach (Guid id in owed.Ids)
        {
            if (earnings.Has(id))
            {
                travellers.Add(id);
            }
        }

        return new CollectedSave
        {
            Sales = changedSales,
            Earnings = earnings,
            Batch = batch,
            Traded = traded,
            OwedTravellers = travellers,
        };
    }
}
