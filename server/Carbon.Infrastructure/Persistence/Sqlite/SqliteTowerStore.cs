// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of challenge tower progress (<c>tower_progress</c>, ADR-095).</summary>
public sealed class SqliteTowerStore : ITowerStore
{
    private const string LoadSql = """
        SELECT highest_floor, week, claimed_mask FROM tower_progress WHERE character_id = @charId;
        """;

    private const string HighestSql = """
        INSERT INTO tower_progress (character_id, highest_floor, week, claimed_mask)
        VALUES (@charId, @floor, 0, 0)
        ON CONFLICT (character_id)
        DO UPDATE SET highest_floor = MAX(tower_progress.highest_floor, excluded.highest_floor);
        """;

    // One statement, so two claims at once cannot both succeed: the losing one matches no row.
    private const string ClaimSql = """
        INSERT INTO tower_progress (character_id, highest_floor, week, claimed_mask)
        VALUES (@charId, 0, @week, @bit)
        ON CONFLICT (character_id)
        DO UPDATE SET
            claimed_mask = CASE WHEN tower_progress.week = @week THEN tower_progress.claimed_mask | @bit ELSE @bit END,
            week = @week
        WHERE tower_progress.week < @week OR (tower_progress.week = @week AND (tower_progress.claimed_mask & @bit) = 0);
        """;

    private const string ReleaseSql = """
        UPDATE tower_progress SET claimed_mask = claimed_mask & ~CAST(@bit AS INTEGER)
        WHERE character_id = @charId AND week = @week;
        """;

    private readonly SqliteConnectionFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="SqliteTowerStore"/> class.</summary>
    public SqliteTowerStore(SqliteConnectionFactory factory) => _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    public async Task<TowerProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(LoadSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@charId", characterId.ToString("D"));
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        return await reader.ReadAsync(ct).ConfigureAwait(false)
            ? new TowerProgressRecord(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2))
            : default;
    }

    /// <inheritdoc/>
    public async Task SaveHighestFloorAsync(Guid characterId, int floor, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(HighestSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@charId", characterId.ToString("D"));
        _ = cmd.Parameters.AddWithValue("@floor", floor);
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> TryClaimAsync(Guid characterId, int week, int milestoneBit, CancellationToken ct = default) =>
        await this.ExecuteClaimAsync(ClaimSql, characterId, week, milestoneBit, ct).ConfigureAwait(false) == 1;

    /// <inheritdoc/>
    public async Task ReleaseClaimAsync(Guid characterId, int week, int milestoneBit, CancellationToken ct = default) =>
        _ = await this.ExecuteClaimAsync(ReleaseSql, characterId, week, milestoneBit, ct).ConfigureAwait(false);

    private async Task<int> ExecuteClaimAsync(string sql, Guid characterId, int week, int milestoneBit, CancellationToken ct)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
#pragma warning disable CA2100 // Both statements are compile-time constants of this type.
        SqliteCommand cmd = new(sql, conn);
#pragma warning restore CA2100
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@charId", characterId.ToString("D"));
        _ = cmd.Parameters.AddWithValue("@week", week);
        _ = cmd.Parameters.AddWithValue("@bit", milestoneBit);
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
