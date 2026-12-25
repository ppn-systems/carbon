// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;

namespace Carbon.Host.Tests;

/// <summary>War results kept in memory, for a run without a database.</summary>
internal sealed class MemoryGuildWarStore : IGuildWarStore
{
    private readonly List<GuildWarResultRecord> _results = [];

    public Task<IReadOnlyList<GuildWarResultRecord>> LoadResultsSinceAsync(long sinceUnixMs, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<GuildWarResultRecord>>([.. _results.Where(result => result.EndedUnixMs >= sinceUnixMs)]);

    public Task SaveResultAsync(GuildWarResultRecord result, CancellationToken ct = default)
    {
        _results.Add(result);
        return Task.CompletedTask;
    }
}
