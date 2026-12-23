// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;

namespace Carbon.Infrastructure.Persistence.InMemory;

/// <summary>In-memory <see cref="IGuildWarStore"/> (tests).</summary>
public sealed class InMemoryGuildWarStore : IGuildWarStore
{
    private readonly Lock _gate = new();
    private readonly List<GuildWarResultRecord> _results = [];

    /// <inheritdoc/>
    public Task<IReadOnlyList<GuildWarResultRecord>> LoadResultsSinceAsync(long sinceUnixMs, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<GuildWarResultRecord>>([.. _results.Where(r => r.EndedUnixMs >= sinceUnixMs)]);
        }
    }

    /// <inheritdoc/>
    public Task SaveResultAsync(GuildWarResultRecord result, CancellationToken ct = default)
    {
        lock (_gate)
        {
            _results.Add(result);
        }

        return Task.CompletedTask;
    }
}
