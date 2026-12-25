// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Testing.Persistence;

/// <summary>In-memory <see cref="IRiftStore"/> of the tests.</summary>
public sealed class InMemoryRiftStore : IRiftStore
{
    private readonly Dictionary<Guid, RiftProgressRecord> _rows = new();
    private readonly Lock _gate = new();

    /// <inheritdoc/>
    public Task<RiftProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_rows.GetValueOrDefault(characterId));
        }
    }

    /// <inheritdoc/>
    public Task SaveAsync(Guid characterId, RiftProgressRecord progress, CancellationToken ct = default)
    {
        lock (_gate)
        {
            _rows[characterId] = _rows.GetValueOrDefault(characterId).Merge(in progress);
        }

        return Task.CompletedTask;
    }
}
