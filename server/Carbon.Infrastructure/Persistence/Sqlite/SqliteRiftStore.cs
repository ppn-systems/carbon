// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of rift progress (<c>rift_progress</c>, ADR-106).</summary>
public sealed class SqliteRiftStore : IRiftStore
{
    private const string LoadSql = """
        SELECT best_tier, day, taken FROM rift_progress WHERE character_id = @charId;
        """;

    // One statement, so a late save can never take back a tier or a reward already counted.
    private const string SaveSql = """
        INSERT INTO rift_progress (character_id, best_tier, day, taken)
        VALUES (@charId, @best, @day, @taken)
        ON CONFLICT (character_id)
        DO UPDATE SET
            best_tier = MAX(rift_progress.best_tier, excluded.best_tier),
            taken = CASE
                WHEN excluded.day > rift_progress.day THEN excluded.taken
                WHEN excluded.day = rift_progress.day THEN MAX(rift_progress.taken, excluded.taken)
                ELSE rift_progress.taken END,
            day = MAX(rift_progress.day, excluded.day);
        """;

    private readonly SqliteConnectionFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="SqliteRiftStore"/> class.</summary>
    public SqliteRiftStore(SqliteConnectionFactory factory) => _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    public async Task<RiftProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(LoadSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@charId", characterId.ToString("D"));
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        return await reader.ReadAsync(ct).ConfigureAwait(false)
            ? new RiftProgressRecord(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2))
            : default;
    }

    /// <inheritdoc/>
    public async Task SaveAsync(Guid characterId, RiftProgressRecord progress, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(SaveSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@charId", characterId.ToString("D"));
        _ = cmd.Parameters.AddWithValue("@best", progress.BestTier);
        _ = cmd.Parameters.AddWithValue("@day", progress.Day);
        _ = cmd.Parameters.AddWithValue("@taken", progress.Taken);
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
