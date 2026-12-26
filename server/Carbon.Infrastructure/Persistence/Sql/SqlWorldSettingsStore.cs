// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>What the stored worlds grow from, in SQL (table <c>world_settings</c>, ADR-175 D1).</summary>
public sealed class SqlWorldSettingsStore : IWorldSettingsStore
{
    private const string InsertIfAbsentSql = """
        INSERT INTO world_settings (world_id, seed, frequency, tile_size, generator, generator_version)
        VALUES (@world, @seed, @frequency, @tile, @generator, @version)
        ON CONFLICT (world_id) DO NOTHING;
        """;

    private const string SelectSql = "SELECT world_id, seed, frequency, tile_size, generator, generator_version FROM world_settings;";

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlWorldSettingsStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlWorldSettingsStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<WorldSettingsRecord>> LoadAllAsync(CancellationToken ct = default) =>
        await _database.RowsAsync(
            SelectSql,
            static reader => new WorldSettingsRecord(
                reader.GetString(0), unchecked((ulong)reader.Number(1)), reader.GetFloat(2), reader.GetFloat(3), reader.GetString(4),
                unchecked((ushort)reader.Number(5))),
            ct).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task AddAsync(IReadOnlyList<WorldSettingsRecord> worlds, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(worlds);
        List<(string Name, object Value)[]> rows = new(worlds.Count);
        for (int i = 0; i < worlds.Count; i++)
        {
            WorldSettingsRecord world = worlds[i];
            rows.Add(
            [
                ("@world", world.WorldId),
                ("@seed", unchecked((long)world.Seed)),
                ("@frequency", world.Frequency),
                ("@tile", world.TileSize),
                ("@generator", world.Generator),
                ("@version", (int)world.GeneratorVersion),
            ]);
        }

        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        _ = await _database.ExecuteRowsAsync(conn, tx, InsertIfAbsentSql, rows, ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }
}
