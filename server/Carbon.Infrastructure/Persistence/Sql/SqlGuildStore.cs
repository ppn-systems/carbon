// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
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
        DbCommand memberCmd = SqlStatements.Command(conn, null, MembersLoadSql);
        await using (ConfiguredAsyncDisposable memberScope = memberCmd.ConfigureAwait(false))
        {
            DbDataReader reader = await memberCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                Guid guildId = SqlStatements.ReadId(reader, 0);
                if (!members.TryGetValue(guildId, out List<GuildMember>? list))
                {
                    list = [];
                    members[guildId] = list;
                }

                (ulong power, byte classId, long lastOnlineSec) = CharacterStandingColumns.Read(reader, 4, 5, 6);
                list.Add(new GuildMember(SqlStatements.ReadId(reader, 1), reader.GetString(2), (GuildRank)reader.GetInt32(3), power, classId, lastOnlineSec, Convert.ToInt64(reader.GetValue(7), System.Globalization.CultureInfo.InvariantCulture) / 1000L));
            }
        }

        List<GuildRecord> guilds = [];
        DbCommand guildCmd = SqlStatements.Command(conn, null, GuildsLoadSql);
        await using ConfiguredAsyncDisposable guildScope = guildCmd.ConfigureAwait(false);
        DbDataReader guildReader = await guildCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable guildReaderScope = guildReader.ConfigureAwait(false);
        while (await guildReader.ReadAsync(ct).ConfigureAwait(false))
        {
            Guid id = SqlStatements.ReadId(guildReader, 0);
            DateTimeOffset created = DateTimeOffset.FromUnixTimeMilliseconds(guildReader.GetInt64(3));
            string notice = await guildReader.IsDBNullAsync(4, ct).ConfigureAwait(false) ? string.Empty : guildReader.GetString(4);
            guilds.Add(new GuildRecord(id, guildReader.GetString(1), guildReader.GetString(2), created, members.TryGetValue(id, out List<GuildMember>? list) ? list : [], notice, Convert.ToInt32(guildReader.GetValue(5), System.Globalization.CultureInfo.InvariantCulture)));
        }

        return guilds;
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
        await SqlStatements.ExecuteAsync(conn, tx, GuildUpsertSql, ct, ("@id", id), ("@name", guild.Name), ("@key", guild.Name.ToLowerInvariant()), ("@tag", guild.Tag), ("@created", guild.CreatedUtc.ToUnixTimeMilliseconds()), ("@notice", guild.Notice ?? string.Empty)).ConfigureAwait(false);
        await SqlStatements.ExecuteAsync(conn, tx, MembersDeleteSql, ct, ("@id", id)).ConfigureAwait(false);
        for (int i = 0; i < guild.Members.Count; i++)
        {
            GuildMember m = guild.Members[i];
            await SqlStatements.ExecuteAsync(conn, tx, MemberInsertSql, ct, ("@character", _database.IdValue(m.CharacterId)), ("@id", id), ("@name", m.Name), ("@rank", (int)m.Rank), ("@joined", m.JoinedUnixSeconds * 1000L)).ConfigureAwait(false);
        }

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
        await SqlStatements.ExecuteAsync(conn, tx, MembersDeleteSql, ct, ("@id", id)).ConfigureAwait(false);
        await SqlStatements.ExecuteAsync(conn, tx, SqlGuildApplicationStore.DeleteByGuildSql, ct, ("@guild", id)).ConfigureAwait(false);
        await SqlStatements.ExecuteAsync(conn, tx, SqlGuildVaultStore.DeleteSlotsOfGuildSql, ct, ("@id", id)).ConfigureAwait(false);
        await SqlStatements.ExecuteAsync(conn, tx, SqlGuildVaultStore.DeleteLogOfGuildSql, ct, ("@id", id)).ConfigureAwait(false);
        await SqlStatements.ExecuteAsync(conn, tx, GuildDeleteSql, ct, ("@id", id)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }
}
