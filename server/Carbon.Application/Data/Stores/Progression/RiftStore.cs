// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Data.Tables.Progression;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.Progression;

/// <summary>Rift progress per character over <c>Nalix.Database</c> (table <c>rift_progress</c>, ADR-106).</summary>
public sealed class RiftStore
{
    private readonly CarbonDatabase _database;

    internal RiftStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads rift progress for <paramref name="characterId"/>.</summary>
    public Task<RiftProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return _database.ReadAsync(characterId, static (snap, id) =>
            snap.TryFindByKey<Guid, RiftProgress>(id, out RiftProgress row)
                ? new RiftProgressRecord(row.BestTier, row.Day, row.Taken)
                : default, ct);
    }

    /// <summary>Saves rift progress monotonically so a late write never lowers best tier or daily reward count.</summary>
    public Task SaveAsync(Guid characterId, RiftProgressRecord progress, CancellationToken ct = default) =>
        _database.WriteAsync("rift_progress", "UPSERT", (characterId, progress), static (tx, state) =>
        {
            TableSet<Guid, RiftProgress> table = tx.Table<Guid, RiftProgress>();
            if (!table.TryFindByKey(state.characterId, out RiftProgress row))
            {
                _ = table.Insert(new RiftProgress
                {
                    CharacterId = state.characterId,
                    BestTier = state.progress.BestTier,
                    Day = state.progress.Day,
                    Taken = state.progress.Taken,
                });
                return;
            }

            row.BestTier = Math.Max(row.BestTier, state.progress.BestTier);
            if (state.progress.Day > row.Day)
            {
                row.Day = state.progress.Day;
                row.Taken = state.progress.Taken;
            }
            else if (state.progress.Day == row.Day)
            {
                row.Taken = Math.Max(row.Taken, state.progress.Taken);
            }

            _ = table.Update(in row);
        }, ct);
}
