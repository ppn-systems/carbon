// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Rift progress per character in SQL (table <c>rift_progress</c>, ADR-106).</summary>
public sealed class SqlRiftStore : IRiftStore
{
    private const string LoadSql = """
        SELECT best_tier, day, taken FROM rift_progress WHERE character_id = @charId;
        """;

    private readonly SqlDatabase _database;
    private readonly string _saveSql;

    /// <summary>Initializes a new instance of the <see cref="SqlRiftStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlRiftStore(SqlDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        // One statement, so a late save can never take back a tier or a reward already counted.
        _saveSql = $"""
            INSERT INTO rift_progress (character_id, best_tier, day, taken)
            VALUES (@charId, @best, @day, @taken)
            ON CONFLICT (character_id)
            DO UPDATE SET
                best_tier = {database.Larger("rift_progress.best_tier", "excluded.best_tier")},
                taken = CASE
                    WHEN excluded.day > rift_progress.day THEN excluded.taken
                    WHEN excluded.day = rift_progress.day THEN {database.Larger("rift_progress.taken", "excluded.taken")}
                    ELSE rift_progress.taken END,
                day = {database.Larger("rift_progress.day", "excluded.day")};
            """;
    }

    /// <inheritdoc/>
    public async Task<RiftProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, LoadSql, ("@charId", _database.IdValue(characterId)));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        return await reader.ReadAsync(ct).ConfigureAwait(false)
            ? new RiftProgressRecord(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2))
            : default;
    }

    /// <inheritdoc/>
    public Task SaveAsync(Guid characterId, RiftProgressRecord progress, CancellationToken ct = default) =>
        _database.ExecuteAsync(
            _saveSql,
            ct,
            ("@charId", _database.IdValue(characterId)),
            ("@best", progress.BestTier),
            ("@day", progress.Day),
            ("@taken", progress.Taken));
}
