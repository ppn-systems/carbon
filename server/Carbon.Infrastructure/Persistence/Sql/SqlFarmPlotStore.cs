// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence.Caching;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Farm plots in SQL (ADR-103; table <c>farm_plots</c>).</summary>
public sealed class SqlFarmPlotStore : IFarmPlotStore
{
    private const string LoadSql = """
        SELECT tile_x, tile_y, owner_id, crop, planted_at, grown_seconds, settled_at, watered_until
        FROM farm_plots
        WHERE world_id = @world;
        """;

    private const string UpsertSql = """
        INSERT INTO farm_plots (world_id, tile_x, tile_y, owner_id, crop, planted_at, grown_seconds, settled_at, watered_until)
        VALUES (@world, @x, @y, @owner, @crop, @planted, @grown, @settled, @watered)
        ON CONFLICT (world_id, tile_x, tile_y)
        DO UPDATE SET
            owner_id = excluded.owner_id,
            crop = excluded.crop,
            planted_at = excluded.planted_at,
            grown_seconds = excluded.grown_seconds,
            settled_at = excluded.settled_at,
            watered_until = excluded.watered_until;
        """;

    private const string DeleteSql = "DELETE FROM farm_plots WHERE world_id = @world AND tile_x = @x AND tile_y = @y;";

    private readonly SqlDatabase _database;
    private readonly CachedCharacterStore _characters;

    /// <summary>Initializes a new instance of the <see cref="SqlFarmPlotStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    /// <param name="characters">The character cache a commit keeps right.</param>
    public SqlFarmPlotStore(SqlDatabase database, CachedCharacterStore characters)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _characters = characters ?? throw new ArgumentNullException(nameof(characters));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<FarmPlotRecord>> LoadAsync(string worldId, CancellationToken ct = default) =>
        await _database.RowsAsync(
            LoadSql,
            reader => new FarmPlotRecord(
                worldId,
                (int)reader.Number(0),
                (int)reader.Number(1),
                unchecked((ulong)reader.Number(2)),
                (byte)reader.Number(3),
                reader.Number(4),
                reader.Number(5),
                reader.Number(6),
                reader.Number(7)),
            ct,
            ("@world", worldId)).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task CommitAsync(FarmCommit commit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(commit);
        using CharacterRowCommit rows = new(_database, _characters, commit.Characters);
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        _ = await _database.ExecuteRowsAsync(conn, tx, DeleteSql, RemovedRows(commit), ct).ConfigureAwait(false);
        _ = await _database.ExecuteRowsAsync(conn, tx, UpsertSql, PlotRows(commit.Plots), ct).ConfigureAwait(false);
        _ = await _database.ExecuteRowsAsync(conn, tx, SqlChunkDeltaStore.UpsertSql, SqlChunkDeltaStore.Rows(commit.Chunks), ct).ConfigureAwait(false);

        // A farm save does not fail for a character that is gone.
        _ = await rows.WriteExistingAsync(conn, tx, ct).ConfigureAwait(false);
        await rows.CommitAsync(tx, ct).ConfigureAwait(false);
    }

    private static (string Name, object Value)[][] RemovedRows(FarmCommit commit)
    {
        (string Name, object Value)[][] rows = new (string, object)[commit.Removed.Count][];
        for (int i = 0; i < rows.Length; i++)
        {
            (int x, int y) = commit.Removed[i];
            rows[i] = [("@world", commit.WorldId), ("@x", x), ("@y", y)];
        }

        return rows;
    }

    private static (string Name, object Value)[][] PlotRows(IReadOnlyList<FarmPlotRecord> plots)
    {
        (string Name, object Value)[][] rows = new (string, object)[plots.Count][];
        for (int i = 0; i < rows.Length; i++)
        {
            FarmPlotRecord plot = plots[i];
            rows[i] =
            [
                ("@world", plot.WorldId),
                ("@x", plot.TileX),
                ("@y", plot.TileY),
                ("@owner", unchecked((long)plot.OwnerId)),
                ("@crop", (int)plot.Crop),
                ("@planted", plot.PlantedAt),
                ("@grown", plot.GrownSeconds),
                ("@settled", plot.SettledAt),
                ("@watered", plot.WateredUntil),
            ];
        }

        return rows;
    }
}
