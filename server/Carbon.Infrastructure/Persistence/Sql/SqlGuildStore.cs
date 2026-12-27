// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social.Guilds;
using Carbon.Social.Guilds;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Guilds with their members over plain ADO.NET (ADR-060; tables <c>guilds</c>, <c>guild_members</c>), the same SQL on SQLite and PostgreSQL.</summary>
public sealed class SqlGuildStore : IGuildStore
{
    private const string GuildsLoadSql = "SELECT guild_id, name, tag, created_at_ms, notice, renown FROM guilds;";

    private const string MembersLoadSql = """
        SELECT m.guild_id, m.character_id, m.character_name, m.rank, c.power, c.class_id, c.last_online_ms, m.joined_at_ms
        FROM guild_members m
        LEFT JOIN characters c ON c.id = m.character_id;
        """;

    private const string GuildUpsertSql = """
        INSERT INTO guilds (guild_id, name, name_key, tag, created_at_ms, notice)
        VALUES (@id, @name, @key, @tag, @created, @notice)
        ON CONFLICT (guild_id) DO UPDATE SET name = excluded.name, name_key = excluded.name_key, tag = excluded.tag, notice = excluded.notice;
        """;

    private const string MembersDeleteSql = "DELETE FROM guild_members WHERE guild_id = @id;";

    private const string MemberInsertSql = """
        INSERT INTO guild_members (character_id, guild_id, character_name, rank, joined_at_ms)
        VALUES (@character, @id, @name, @rank, @joined)
        ON CONFLICT (character_id) DO UPDATE SET guild_id = excluded.guild_id, character_name = excluded.character_name, rank = excluded.rank,
            joined_at_ms = excluded.joined_at_ms;
        """;

    private const string GuildDeleteSql = "DELETE FROM guilds WHERE guild_id = @id;";

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlGuildStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlGuildStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<GuildRecord>> LoadGuildsAsync(CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        Dictionary<Guid, List<GuildMember>> members = [];
        await SqlStatements.ReadAsync(
            conn,
            null,
            MembersLoadSql,
            reader =>
            {
                Guid guildId = reader.ReadId(0);
                if (!members.TryGetValue(guildId, out List<GuildMember>? list))
                {
                    list = [];
                    members[guildId] = list;
                }

                list.Add(ReadMember(reader));
                return true;
            },
            ct).ConfigureAwait(false);

        return await SqlStatements.RowsAsync(
            conn,
            null,
            GuildsLoadSql,
            reader =>
            {
                Guid id = reader.ReadId(0);
                return new GuildRecord(
                    id,
                    reader.GetString(1),
                    reader.GetString(2),
                    DateTimeOffset.FromUnixTimeMilliseconds(reader.Number(3)),
                    members.TryGetValue(id, out List<GuildMember>? list) ? list : [],
                    reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                    (int)reader.Number(5));
            },
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task SaveGuildAsync(GuildRecord guild, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(guild);
        object id = _database.IdValue(guild.GuildId);
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, GuildUpsertSql, ct, ("@id", id), ("@name", guild.Name), ("@key", guild.Name.ToLowerInvariant()), ("@tag", guild.Tag), ("@created", guild.CreatedUtc.ToUnixTimeMilliseconds()), ("@notice", guild.Notice ?? string.Empty)).ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, MembersDeleteSql, ct, ("@id", id)).ConfigureAwait(false);
        (string Name, object Value)[][] rows = new (string, object)[guild.Members.Count][];
        for (int i = 0; i < rows.Length; i++)
        {
            GuildMember m = guild.Members[i];
            rows[i] =
            [
                ("@character", _database.IdValue(m.CharacterId)),
                ("@id", id),
                ("@name", m.Name),
                ("@rank", (int)m.Rank),
                ("@joined", m.JoinedUnixSeconds * 1000L),
            ];
        }

        _ = await _database.ExecuteRowsAsync(conn, tx, MemberInsertSql, rows, ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task DeleteGuildAsync(Guid guildId, CancellationToken ct = default)
    {
        object id = _database.IdValue(guildId);
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, MembersDeleteSql, ct, ("@id", id)).ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, SqlGuildApplicationStore.DeleteByGuildSql, ct, ("@guild", id)).ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, SqlGuildVaultStore.DeleteSlotsOfGuildSql, ct, ("@id", id)).ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, SqlGuildVaultStore.DeleteLogOfGuildSql, ct, ("@id", id)).ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, GuildDeleteSql, ct, ("@id", id)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    private static GuildMember ReadMember(DbDataReader reader)
    {
        (ulong power, byte classId, long lastOnlineSec) = CharacterStandingColumns.Read(reader, 4, 5, 6);
        return new GuildMember(reader.ReadId(1), reader.GetString(2), (GuildRank)reader.Number(3), power, classId, lastOnlineSec, reader.Number(7) / 1000L);
    }
}
