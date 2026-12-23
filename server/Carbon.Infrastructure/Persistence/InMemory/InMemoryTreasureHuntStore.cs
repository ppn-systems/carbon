// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.InMemory;

/// <summary>In-memory <see cref="ITreasureHuntStore"/> (tests and stores without a database).</summary>
public sealed class InMemoryTreasureHuntStore : ITreasureHuntStore
{
    private readonly ConcurrentDictionary<Guid, TreasureHuntRecord> _rows = new();

    /// <inheritdoc/>
    public Task<TreasureHuntRecord?> LoadAsync(Guid characterId, CancellationToken ct = default) =>
        Task.FromResult(_rows.TryGetValue(characterId, out TreasureHuntRecord? row) ? row : null);

    /// <inheritdoc/>
    public Task UpsertAsync(TreasureHuntRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        _rows[record.CharacterId] = record;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task DeleteAsync(Guid characterId, CancellationToken ct = default)
    {
        _ = _rows.TryRemove(characterId, out _);
        return Task.CompletedTask;
    }
}
