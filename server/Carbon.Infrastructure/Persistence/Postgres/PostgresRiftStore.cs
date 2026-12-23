// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of rift progress (<c>rift_progress</c>, ADR-106).</summary>
public sealed class PostgresRiftStore : IRiftStore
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
            best_tier = GREATEST(rift_progress.best_tier, excluded.best_tier),
            taken = CASE
                WHEN excluded.day > rift_progress.day THEN excluded.taken
                WHEN excluded.day = rift_progress.day THEN GREATEST(rift_progress.taken, excluded.taken)
                ELSE rift_progress.taken END,
            day = GREATEST(rift_progress.day, excluded.day);
        """;

    private readonly NpgsqlDataSource _dataSource;

    /// <summary>Initializes a new instance of the <see cref="PostgresRiftStore"/> class.</summary>
    public PostgresRiftStore(NpgsqlDataSource dataSource) => _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

    /// <inheritdoc/>
    public async Task<RiftProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        NpgsqlCommand cmd = new(LoadSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@charId", characterId);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        return await reader.ReadAsync(ct).ConfigureAwait(false)
            ? new RiftProgressRecord(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2))
            : default;
    }

    /// <inheritdoc/>
    public async Task SaveAsync(Guid characterId, RiftProgressRecord progress, CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        NpgsqlCommand cmd = new(SaveSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@charId", characterId);
        _ = cmd.Parameters.AddWithValue("@best", progress.BestTier);
        _ = cmd.Parameters.AddWithValue("@day", progress.Day);
        _ = cmd.Parameters.AddWithValue("@taken", progress.Taken);
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
