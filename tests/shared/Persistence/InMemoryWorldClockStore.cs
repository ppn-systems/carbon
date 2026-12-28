// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Maps.Days;

namespace Carbon.Testing.Persistence;

/// <summary>Kept clocks in memory.</summary>
internal sealed class InMemoryWorldClockStore : IWorldClockStore
{
    private readonly ConcurrentDictionary<string, WorldClockState> _clocks = new();

    public Task<WorldClockState?> LoadAsync(string worldId, CancellationToken ct = default) =>
        Task.FromResult<WorldClockState?>(_clocks.TryGetValue(worldId, out WorldClockState state) ? state : null);

    public Task SaveAsync(string worldId, WorldClockState state, CancellationToken ct = default)
    {
        _clocks[worldId] = state;
        return Task.CompletedTask;
    }
}
