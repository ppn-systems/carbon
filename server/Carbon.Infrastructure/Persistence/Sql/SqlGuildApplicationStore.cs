// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Pending guild applications over plain ADO.NET (ADR-066; table <c>guild_applications</c>).</summary>
public sealed class SqlGuildApplicationStore : IGuildApplicationStore
{
    /// <summary>Deletes every application to one guild (<c>@guild</c>); the end of a guild runs it in its own transaction.</summary>
    internal const string DeleteByGuildSql = "DELETE FROM guild_applications WHERE guild_id = @guild;";

    private const string ApplicationsLoadSql = """
        SELECT a.guild_id, a.character_id, a.character_name, a.created_at_ms, c.power, c.class_id
        FROM guild_applications a
        LEFT JOIN characters c ON c.id = a.character_id;
        """;

    private const string ApplicationUpsertSql = """
        INSERT INTO guild_applications (guild_id, character_id, character_name, created_at_ms)
        VALUES (@guild, @character, @name, @created)
        ON CONFLICT (guild_id, character_id) DO UPDATE SET character_name = excluded.character_name, created_at_ms = excluded.created_at_ms;
        """;

    private const string ApplicationDeleteSql = "DELETE FROM guild_applications WHERE guild_id = @guild AND character_id = @character;";

    private const string ApplicationsDeleteByCharacterSql = "DELETE FROM guild_applications WHERE character_id = @character;";

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlGuildApplicationStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlGuildApplicationStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<GuildApplicationRecord>> LoadGuildApplicationsAsync(CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, ApplicationsLoadSql);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        List<GuildApplicationRecord> apps = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            DateTimeOffset created = DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3));
            (ulong power, byte classId) = CharacterStandingColumns.Read(reader, 4, 5);
            apps.Add(new GuildApplicationRecord(SqlStatements.ReadId(reader, 0), SqlStatements.ReadId(reader, 1), reader.GetString(2), created, power, classId));
        }

        return apps;
    }

    /// <inheritdoc/>
    public async Task UpsertGuildApplicationAsync(GuildApplicationRecord application, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(application);
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        await SqlStatements.ExecuteAsync(
            conn,
            null,
            ApplicationUpsertSql,
            ct,
            ("@guild", _database.IdValue(application.GuildId)),
            ("@character", _database.IdValue(application.CharacterId)),
            ("@name", application.CharacterName),
            ("@created", application.CreatedUtc.ToUnixTimeMilliseconds())).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task DeleteGuildApplicationAsync(Guid guildId, Guid characterId, CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        await SqlStatements.ExecuteAsync(
            conn,
            null,
            ApplicationDeleteSql,
            ct,
            ("@guild", _database.IdValue(guildId)),
            ("@character", _database.IdValue(characterId))).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task DeleteGuildApplicationsForCharacterAsync(Guid characterId, CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        await SqlStatements.ExecuteAsync(conn, null, ApplicationsDeleteByCharacterSql, ct, ("@character", _database.IdValue(characterId))).ConfigureAwait(false);
    }
}
