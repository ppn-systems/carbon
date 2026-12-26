// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>The world's terrain settings in SQL (table <c>world_settings</c>, ADR-128).</summary>
public sealed class SqlWorldSettingsStore : IWorldSettingsStore
{
    private const string InsertIfAbsentSql = """
        INSERT INTO world_settings (id, seed, frequency, tile_size)
        VALUES (1, @seed, @frequency, @tile)
        ON CONFLICT (id) DO NOTHING;
        """;

    private const string SelectSql = "SELECT seed, frequency, tile_size FROM world_settings WHERE id = 1;";

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlWorldSettingsStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlWorldSettingsStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<WorldSettingsRecord> GetOrCreateAsync(WorldSettingsRecord candidate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        _ = await _database.ExecuteAsync(
            InsertIfAbsentSql,
            ct,
            ("@seed", unchecked((long)candidate.Seed)),
            ("@frequency", candidate.Frequency),
            ("@tile", candidate.TileSize)).ConfigureAwait(false);

        return await _database.FirstAsync<WorldSettingsRecord>(
            SelectSql, static reader => new WorldSettingsRecord(unchecked((ulong)reader.Number(0)), reader.GetFloat(1), reader.GetFloat(2)), ct)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("world_settings has no row after insert.");
    }
}
