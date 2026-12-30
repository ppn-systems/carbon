// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Persistence.World;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Data.Stores.Progression;
using Carbon.Application.Data.Tables.World;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.World;

/// <summary>Commits farm plots, chunk deltas, bounty boards, and character rows in one atomic transaction (ADR-103 D9, ADR-175 D7).</summary>
public sealed class WorldRowsStore
{
    private readonly CarbonDatabase _database;

    internal WorldRowsStore(CarbonDatabase database) => _database = database;

    /// <summary>Writes all rows belonging to a world save atomically.</summary>
    public Task CommitAsync(WorldRowsCommit commit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(commit);

        return _database.WriteAsync(commit, static (tx, c) =>
        {

            TableSet<ulong, FarmPlot> plots = tx.Table<ulong, FarmPlot>();
            for (int i = 0; i < c.Removed.Count; i++)
            {
                (int x, int y) = c.Removed[i];
                if (plots.TryFindByUniqueIndex(FarmPlot.IndexByWorldIdAndTileXAndTileY, (c.WorldId, x, y), out FarmPlot existing))
                {
                    _ = plots.Delete(existing.Id);
                }
            }

            for (int i = 0; i < c.Plots.Count; i++)
            {
                FarmPlotRecord p = c.Plots[i];
                if (plots.TryFindByUniqueIndex(FarmPlot.IndexByWorldIdAndTileXAndTileY, (p.WorldId, p.TileX, p.TileY), out FarmPlot existing))
                {
                    existing.OwnerId = p.OwnerId;
                    existing.Crop = p.Crop;
                    existing.PlantedAt = p.PlantedAt;
                    existing.GrownSeconds = p.GrownSeconds;
                    existing.SettledAt = p.SettledAt;
                    existing.WateredUntil = p.WateredUntil;
                    _ = plots.Update(in existing);
                }
                else
                {
                    _ = plots.Insert(new FarmPlot
                    {
                        WorldId = p.WorldId,
                        TileX = p.TileX,
                        TileY = p.TileY,
                        OwnerId = p.OwnerId,
                        Crop = p.Crop,
                        PlantedAt = p.PlantedAt,
                        GrownSeconds = p.GrownSeconds,
                        SettledAt = p.SettledAt,
                        WateredUntil = p.WateredUntil,
                    });
                }
            }

            if (c.Chunks.Count > 0)
            {
                ChunkDeltaStore.WriteBatch(tx, c.Chunks);
            }

            if (c.Boards.Count > 0)
            {
                BountyStore.WriteBatch(tx, c.Boards);
            }

            if (c.Characters.Count > 0)
            {
                CharacterStore.WriteBatch(tx, c.Characters, ignoreMissing: true);
            }
        }, ct);
    }
}
