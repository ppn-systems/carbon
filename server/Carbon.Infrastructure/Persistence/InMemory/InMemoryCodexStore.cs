// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.InMemory;

/// <summary>In-memory <see cref="ICodexStore"/> for tests and ephemeral worlds (ADR-079).</summary>
public sealed class InMemoryCodexStore : ICodexStore
{
    private readonly ConcurrentDictionary<Guid, CharacterCodexRecord> _records = new();

    /// <inheritdoc/>
    public Task<CharacterCodexRecord?> LoadAsync(Guid characterId, CancellationToken ct = default) =>
        Task.FromResult(_records.TryGetValue(characterId, out CharacterCodexRecord? record) ? record : null);

    /// <inheritdoc/>
    public Task UpsertAsync(CharacterCodexRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        _records[record.CharacterId] = record;
        return Task.CompletedTask;
    }
}
