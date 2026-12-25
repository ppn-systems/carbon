// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence.Sql;

namespace Carbon.Infrastructure.Persistence;

/// <summary>Achievement progress in SQL (ADR-108 D7, table <c>character_achievements</c>).</summary>
public abstract class SqlAchievementStore : IAchievementStore
{
    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlAchievementStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    protected SqlAchievementStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    private const string LoadSql = "SELECT counters, earned, title_id FROM character_achievements WHERE character_id = @character;";

    private const string UpsertSql = """
        INSERT INTO character_achievements (character_id, counters, earned, title_id)
        VALUES (@character, @counters, @earned, @title)
        ON CONFLICT (character_id)
        DO UPDATE SET counters = excluded.counters, earned = excluded.earned, title_id = excluded.title_id;
        """;

    /// <inheritdoc/>
    public async Task<CharacterAchievementRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = conn.CreateCommand();
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        cmd.CommandText = LoadSql;
        this.Add(cmd, "@character", _database.IdValue(characterId));
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        return await reader.ReadAsync(ct).ConfigureAwait(false)
            ? new CharacterAchievementRecord(characterId, reader.GetString(0), reader.GetString(1), reader.GetString(2))
            : null;
    }

    /// <inheritdoc/>
    public async Task UpsertAsync(CharacterAchievementRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = conn.CreateCommand();
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        cmd.CommandText = UpsertSql;
        this.Add(cmd, "@character", _database.IdValue(record.CharacterId));
        this.Add(cmd, "@counters", record.Counters);
        this.Add(cmd, "@earned", record.Earned);
        this.Add(cmd, "@title", record.TitleId);
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private void Add(DbCommand cmd, string name, object value)
    {
        DbParameter parameter = cmd.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        _ = cmd.Parameters.Add(parameter);
    }
}
