// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.World;
using Carbon.Application.Data.Stores.World;
using Carbon.Economy.Trading;

namespace Carbon.Application.World.Commerce;

/// <summary>The sales of a world's traders on their way to and from the <see cref="TraderStockStore"/>.</summary>
internal sealed class TraderSalesLedger
{
    private readonly TraderBook _book;
    private readonly TraderStockStore _store;

    public TraderSalesLedger(TraderBook book, TraderStockStore store)
    {
        _book = book ?? throw new ArgumentNullException(nameof(book));
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <summary>Reads the persisted sales. Call once at boot, then pass them to <see cref="ImportLocked"/>.</summary>
    public Task<IReadOnlyList<TraderStockRecord>> ReadAsync(CancellationToken ct = default) => _store.LoadAllAsync(ct);

    /// <summary>Imports persisted sales. Call under the world lock.</summary>
    public void ImportLocked(IReadOnlyList<TraderStockRecord> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        foreach (TraderStockRecord row in rows)
        {
            _book.Import(TraderSalesCodec.Decode(row));
        }
    }

    /// <summary>Takes the sales changed since the last flush. Call under the world lock.</summary>
    public List<TraderSalesRecord> TakeChangedLocked()
    {
        List<TraderSalesRecord> changed = [];
        _book.DrainDirty(changed);
        return changed;
    }

    /// <summary>
    /// Saves taken sales outside the world lock and, if the store fails, marks them changed again under
    /// <paramref name="gate"/>, the world lock.
    /// </summary>
    public async Task SaveOrPutBackAsync(List<TraderSalesRecord> changed, Lock gate, CancellationToken ct)
    {
        try
        {
            await this.SaveAsync(changed, ct).ConfigureAwait(false);
        }
        catch
        {
            lock (gate)
            {
                this.PutBackLocked(changed);
            }

            throw;
        }
    }

    /// <summary>Saves taken sales outside the world lock; on failure pass them to <see cref="PutBackLocked"/>.</summary>
    public Task SaveAsync(List<TraderSalesRecord> changed, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(changed);
        if (changed.Count == 0)
        {
            return Task.CompletedTask;
        }

        List<TraderStockRecord> rows = new(changed.Count);
        foreach (TraderSalesRecord record in changed)
        {
            rows.Add(TraderSalesCodec.Encode(record));
        }

        return _store.SaveBatchAsync(rows, ct);
    }

    /// <summary>Marks sales whose save failed changed again, for the next flush. Call under the world lock.</summary>
    public void PutBackLocked(List<TraderSalesRecord> changed)
    {
        ArgumentNullException.ThrowIfNull(changed);
        foreach (TraderSalesRecord record in changed)
        {
            _book.MarkDirty(record.TraderKey);
        }
    }
}
