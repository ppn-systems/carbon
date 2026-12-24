// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Host.Tests;

/// <summary>Keeps committed farm plots and can refuse a commit.</summary>
internal sealed class MemoryFarmPlotStore : IFarmPlotStore
{
    public Dictionary<(int X, int Y), FarmPlotRecord> Rows { get; } = [];

    public List<FarmCommit> Commits { get; } = [];

    public bool Fails { get; set; }

    public Task<IReadOnlyList<FarmPlotRecord>> LoadAsync(string worldId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<FarmPlotRecord>>([.. this.Rows.Values]);

    public Task CommitAsync(FarmCommit commit, CancellationToken ct = default)
    {
        if (this.Fails)
        {
            throw new IOException("the disk is gone");
        }

        this.Commits.Add(commit with { Characters = [.. commit.Characters] }); // The world reuses the list.
        foreach ((int x, int y) in commit.Removed)
        {
            _ = this.Rows.Remove((x, y));
        }

        foreach (FarmPlotRecord plot in commit.Plots)
        {
            this.Rows[(plot.TileX, plot.TileY)] = plot;
        }

        return Task.CompletedTask;
    }
}
