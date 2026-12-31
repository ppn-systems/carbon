// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Application.World.Core.Persistence;

/// <summary>
/// The rows that changed and are not stored yet. A save copies them, stores each one and forgets a row only if it did not
/// change meanwhile; a row that fails stays for the next call. The gate is its owner's leaf lock: nothing is called while
/// it is held.
/// </summary>
internal sealed class ChangedRows<TRow>(Lock gate)
    where TRow : struct, IEquatable<TRow>
{
    private readonly Dictionary<Guid, TRow> _rows = [];

    public bool TryGet(Guid id, out TRow row)
    {
        lock (gate)
        {
            return _rows.TryGetValue(id, out row);
        }
    }

    /// <summary>Adds to <paramref name="ids"/> the rows that are not stored yet.</summary>
    public void CopyIdsTo(ISet<Guid> ids)
    {
        lock (gate)
        {
            ids.UnionWith(_rows.Keys);
        }
    }

    /// <summary>Notes the row as it is now.</summary>
    public void Set(Guid id, TRow row)
    {
        lock (gate)
        {
            _rows[id] = row;
        }
    }

    public async Task SaveAsync(Func<Guid, TRow, CancellationToken, Task> store, Action<Exception> onFailure, CancellationToken ct)
    {
        KeyValuePair<Guid, TRow>[] changed;
        lock (gate)
        {
            if (_rows.Count == 0)
            {
                return;
            }

            changed = [.. _rows];
        }

        foreach ((Guid id, TRow row) in changed)
        {
            try
            {
                await store(id, row, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                onFailure(ex);
                continue;
            }

            lock (gate)
            {
                if (_rows.TryGetValue(id, out TRow now) && now.Equals(row))
                {
                    _ = _rows.Remove(id);
                }
            }
        }
    }
}
