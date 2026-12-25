// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Challenge tower progress in SQL (table <c>tower_progress</c>, ADR-095).</summary>
public sealed class SqlTowerStore : ITowerStore
{
    private const string LoadSql = """
        SELECT highest_floor, week, claimed_mask FROM tower_progress WHERE character_id = @charId;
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

    private readonly SqlDatabase _database;
    private readonly string _highestSql;

    /// <summary>Initializes a new instance of the <see cref="SqlTowerStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlTowerStore(SqlDatabase database)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _highestSql = $"""
            INSERT INTO tower_progress (character_id, highest_floor, week, claimed_mask)
            VALUES (@charId, @floor, 0, 0)
            ON CONFLICT (character_id)
            DO UPDATE SET highest_floor = {database.Larger("tower_progress.highest_floor", "excluded.highest_floor")};
            """;
    }

    /// <inheritdoc/>
    public async Task<TowerProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, LoadSql, ("@charId", _database.IdValue(characterId)));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        return await reader.ReadAsync(ct).ConfigureAwait(false)
            ? new TowerProgressRecord(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2))
            : default;
    }

    /// <inheritdoc/>
    public Task SaveHighestFloorAsync(Guid characterId, int floor, CancellationToken ct = default) =>
        _database.ExecuteAsync(_highestSql, ct, ("@charId", _database.IdValue(characterId)), ("@floor", floor));

    /// <inheritdoc/>
    public async Task<bool> TryClaimAsync(Guid characterId, int week, int milestoneBit, CancellationToken ct = default) =>
        await this.ExecuteClaimAsync(ClaimSql, characterId, week, milestoneBit, ct).ConfigureAwait(false) == 1;

    /// <inheritdoc/>
    public Task ReleaseClaimAsync(Guid characterId, int week, int milestoneBit, CancellationToken ct = default) =>
        this.ExecuteClaimAsync(ReleaseSql, characterId, week, milestoneBit, ct);

    private Task<int> ExecuteClaimAsync(string sql, Guid characterId, int week, int milestoneBit, CancellationToken ct) =>
        _database.ExecuteAsync(sql, ct, ("@charId", _database.IdValue(characterId)), ("@week", week), ("@bit", milestoneBit));
}
