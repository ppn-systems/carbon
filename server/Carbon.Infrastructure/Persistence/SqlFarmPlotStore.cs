// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence;

/// <summary>Farm plots in SQL (table <c>farm_plots</c>, migration <c>0040_farm_plots</c>).</summary>
public abstract class SqlFarmPlotStore : SqlCommitStore, IFarmPlotStore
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

    /// <inheritdoc/>
    public async Task<IReadOnlyList<FarmPlotRecord>> LoadAsync(string worldId, CancellationToken ct = default)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, LoadSql, ("@world", worldId));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);

        List<FarmPlotRecord> plots = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            plots.Add(new FarmPlotRecord(
                worldId,
                (int)Number(reader, 0),
                (int)Number(reader, 1),
                unchecked((ulong)Number(reader, 2)),
                (byte)Number(reader, 3),
                Number(reader, 4),
                Number(reader, 5),
                Number(reader, 6),
                Number(reader, 7)));
        }

        return plots;
    }

    /// <inheritdoc/>
    public async Task CommitAsync(FarmCommit commit, CancellationToken ct = default)
    {
        System.ArgumentNullException.ThrowIfNull(commit);
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        foreach ((int x, int y) in commit.Removed)
        {
            _ = await ExecuteAsync(conn, tx, DeleteSql, ct, ("@world", commit.WorldId), ("@x", x), ("@y", y)).ConfigureAwait(false);
        }

        foreach (FarmPlotRecord plot in commit.Plots)
        {
            _ = await ExecuteAsync(
                conn,
                tx,
                UpsertSql,
                ct,
                ("@world", plot.WorldId),
                ("@x", plot.TileX),
                ("@y", plot.TileY),
                ("@owner", unchecked((long)plot.OwnerId)),
                ("@crop", (int)plot.Crop),
                ("@planted", plot.PlantedAt),
                ("@grown", plot.GrownSeconds),
                ("@settled", plot.SettledAt),
                ("@watered", plot.WateredUntil)).ConfigureAwait(false);
        }

        foreach (ChunkDeltaRecord chunk in commit.Chunks)
        {
            _ = await ExecuteAsync(
                conn,
                tx,
                PersistenceStoreSql.ChunkDeltaUpsertSql,
                ct,
                ("@world_id", chunk.WorldId),
                ("@cx", chunk.ChunkX),
                ("@cy", chunk.ChunkY),
                ("@rev", (long)chunk.Revision),
                ("@ver", (int)chunk.GeneratorVersion),
                ("@payload", chunk.Payload),
                ("@updated", this.TimeValue(chunk.UpdatedAtUtc))).ConfigureAwait(false);
        }

        await this.WriteCharactersAsync(conn, tx, commit.Characters, ct).ConfigureAwait(false);

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Updates the character rows inside <paramref name="tx"/>; a server database sends them in one round trip.</summary>
    protected virtual async Task WriteCharactersAsync(
        DbConnection conn, DbTransaction tx, IReadOnlyList<CharacterRecord> characters, CancellationToken ct)
    {
        System.ArgumentNullException.ThrowIfNull(characters);
        foreach (CharacterRecord character in characters)
        {
            await this.WriteCharacterAsync(conn, tx, character, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Converts a timestamp to the value the provider stores.</summary>
    protected abstract object TimeValue(System.DateTimeOffset value);
}
