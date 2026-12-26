// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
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
    public async Task<IReadOnlyList<GuildApplicationRecord>> LoadGuildApplicationsAsync(CancellationToken ct = default) =>
        await _database.RowsAsync(ApplicationsLoadSql, ReadApplication, ct).ConfigureAwait(false);

    /// <inheritdoc/>
    public Task UpsertGuildApplicationAsync(GuildApplicationRecord application, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(application);
        return _database.ExecuteAsync(
            ApplicationUpsertSql,
            ct,
            ("@guild", _database.IdValue(application.GuildId)),
            ("@character", _database.IdValue(application.CharacterId)),
            ("@name", application.CharacterName),
            ("@created", application.CreatedUtc.ToUnixTimeMilliseconds()));
    }

    /// <inheritdoc/>
    public Task DeleteGuildApplicationAsync(Guid guildId, Guid characterId, CancellationToken ct = default) =>
        _database.ExecuteAsync(ApplicationDeleteSql, ct, ("@guild", _database.IdValue(guildId)), ("@character", _database.IdValue(characterId)));

    /// <inheritdoc/>
    public Task DeleteGuildApplicationsForCharacterAsync(Guid characterId, CancellationToken ct = default) =>
        _database.ExecuteAsync(ApplicationsDeleteByCharacterSql, ct, ("@character", _database.IdValue(characterId)));

    private static GuildApplicationRecord ReadApplication(DbDataReader reader)
    {
        (ulong power, byte classId) = CharacterStandingColumns.Read(reader, 4, 5);
        return new GuildApplicationRecord(
            reader.ReadId(0), reader.ReadId(1), reader.GetString(2), DateTimeOffset.FromUnixTimeMilliseconds(reader.Number(3)), power, classId);
    }
}
