// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Host.Tests;

/// <summary>Keeps committed farm plots and can refuse a commit of a world save.</summary>
internal sealed class MemoryFarmPlotStore : IFarmPlotStore, IWorldRowsStore
{
    public Dictionary<(int X, int Y), FarmPlotRecord> Rows { get; } = [];

    public List<WorldRowsCommit> Commits { get; } = [];

    public bool Fails { get; set; }

    /// <summary>Gets or sets what a commit waits for before it is stored.</summary>
    public Task? Hold { get; set; }

    /// <summary>Gets whether a commit waits for <see cref="Hold"/>.</summary>
    public bool Holding { get; private set; }

    public Task<IReadOnlyList<FarmPlotRecord>> LoadAsync(string worldId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<FarmPlotRecord>>([.. this.Rows.Values]);

    public async Task CommitAsync(WorldRowsCommit commit, CancellationToken ct = default)
    {
        if (this.Fails)
        {
            throw new IOException("the disk is gone");
        }

        WorldRowsCommit copy = commit with { Characters = [.. commit.Characters] }; // The world reuses the list.
        if (this.Hold is { } hold)
        {
            this.Holding = true;
            await hold.ConfigureAwait(false);
            this.Holding = false;
        }

        this.Commits.Add(copy);
        foreach ((int x, int y) in commit.Removed)
        {
            _ = this.Rows.Remove((x, y));
        }

        foreach (FarmPlotRecord plot in commit.Plots)
        {
            this.Rows[(plot.TileX, plot.TileY)] = plot;
        }
    }
}
