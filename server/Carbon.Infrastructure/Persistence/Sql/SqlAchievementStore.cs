// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Achievement progress in SQL (ADR-108 D7, table <c>character_achievements</c>).</summary>
public sealed class SqlAchievementStore : IAchievementStore
{
    private const string LoadSql = "SELECT counters, earned, title_id FROM character_achievements WHERE character_id = @character;";

    private const string UpsertSql = """
        INSERT INTO character_achievements (character_id, counters, earned, title_id)
        VALUES (@character, @counters, @earned, @title)
        ON CONFLICT (character_id)
        DO UPDATE SET counters = excluded.counters, earned = excluded.earned, title_id = excluded.title_id;
        """;

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlAchievementStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlAchievementStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public Task<CharacterAchievementRecord?> LoadAsync(Guid characterId, CancellationToken ct = default) =>
        _database.FirstAsync<CharacterAchievementRecord>(
            LoadSql,
            reader => new CharacterAchievementRecord(characterId, reader.GetString(0), reader.GetString(1), reader.GetString(2)),
            ct,
            ("@character", _database.IdValue(characterId)));

    /// <inheritdoc/>
    public Task UpsertAsync(CharacterAchievementRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        return _database.ExecuteAsync(
            UpsertSql,
            ct,
            ("@character", _database.IdValue(record.CharacterId)),
            ("@counters", record.Counters),
            ("@earned", record.Earned),
            ("@title", record.TitleId));
    }
}
