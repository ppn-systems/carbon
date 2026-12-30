// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Persistence.Handover;

namespace Carbon.Application.World.Persistence;

/// <summary>
/// The order of a save of a world's rows, which keeps a saved bag from running ahead of what paid for it: the trader's
/// stock, a rift's day count, a hunt (ADR-088) and a plot (ADR-103).
/// </summary>
internal sealed class WorldSaveOrder(
    Lock gate, TraderSalesLedger sales, SaveCollection collection, EarningsBeforeBags earnings, BagsWithOwed bags)
{
    /// <summary>
    /// Call in the world's save turn, so that an older row never lands after a newer one, and outside the world lock.
    /// </summary>
    /// <returns>The failures of the stores that failed, or null.</returns>
    public async Task<List<Exception>?> SaveAsync(CancellationToken ct)
    {
        CollectedSave collected;
        lock (gate)
        {
            collected = collection.CollectLocked();
        }

        List<Exception>? failures = null;

        // Whatever ends the save, a cancelled store or a turn not waited for, the batch comes to its end.
        try
        {
            // The trader's stock does not hold back the bags when it fails: goods bought are worth keeping, even if the stock
            // forgets the sale.
            try
            {
                await sales.SaveOrPutBackAsync(collected.Sales, gate, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                (failures ??= []).Add(ex);
            }

            // After the collect and before the bags: a rift reward or a won hunt in a collected bag is stored first.
            if (await earnings.SaveAsync(collected, ct).ConfigureAwait(false) is { } lost)
            {
                (failures ??= []).Add(lost);
            }

            lock (gate)
            {
                bags.AddOwedLocked(collected);
            }

            await bags.SaveAsync(collected, ct).ConfigureAwait(false);
        }
        finally
        {
            lock (gate)
            {
                bags.EndLocked(collected);
            }
        }

        if (collected.Batch.Failures.Count > 0)
        {
            (failures ??= []).AddRange(collected.Batch.Failures);
        }

        return failures;
    }
}
