// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence;

/// <summary>Achievement progress in SQL (ADR-108 D7, table <c>character_achievements</c>, migration <c>0044_character_achievements</c>).</summary>
public abstract class SqlAchievementStore : IAchievementStore
{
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
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = conn.CreateCommand();
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        cmd.CommandText = LoadSql;
        this.Add(cmd, "@character", this.IdValue(characterId));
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
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = conn.CreateCommand();
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        cmd.CommandText = UpsertSql;
        this.Add(cmd, "@character", this.IdValue(record.CharacterId));
        this.Add(cmd, "@counters", record.Counters);
        this.Add(cmd, "@earned", record.Earned);
        this.Add(cmd, "@title", record.TitleId);
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Opens a connection.</summary>
    protected abstract Task<DbConnection> OpenAsync(CancellationToken ct);

    /// <summary>Gets the parameter value of an id column.</summary>
    protected abstract object IdValue(Guid id);

    private void Add(DbCommand cmd, string name, object value)
    {
        DbParameter parameter = cmd.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        _ = cmd.Parameters.Add(parameter);
    }
}
