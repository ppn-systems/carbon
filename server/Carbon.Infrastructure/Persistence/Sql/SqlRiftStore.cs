// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
    public Task<RiftProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default) =>
        _database.FirstAsync<RiftProgressRecord>(
            LoadSql,
            static reader => new RiftProgressRecord((int)reader.Number(0), (int)reader.Number(1), (int)reader.Number(2)),
            ct,
            ("@charId", _database.IdValue(characterId)));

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
