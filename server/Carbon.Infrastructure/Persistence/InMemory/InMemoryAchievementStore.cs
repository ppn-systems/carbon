// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.InMemory;

/// <summary>In-memory <see cref="IAchievementStore"/> for tests and ephemeral worlds (ADR-108).</summary>
public sealed class InMemoryAchievementStore : IAchievementStore
{
    private readonly ConcurrentDictionary<Guid, CharacterAchievementRecord> _records = new();

    /// <inheritdoc/>
    public Task<CharacterAchievementRecord?> LoadAsync(Guid characterId, CancellationToken ct = default) =>
        Task.FromResult(_records.TryGetValue(characterId, out CharacterAchievementRecord? record) ? record : null);

    /// <inheritdoc/>
    public Task UpsertAsync(CharacterAchievementRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        _records[record.CharacterId] = record;
        return Task.CompletedTask;
    }
}
