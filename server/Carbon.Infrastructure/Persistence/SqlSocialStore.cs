// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;

namespace Carbon.Infrastructure.Persistence;

/// <summary>
/// Friend lists and guilds over plain ADO.NET (ADR-060; tables <c>friends</c>, <c>guilds</c>, <c>guild_members</c>,
/// migration <c>0029_friends_guilds</c>). The SQL is the same on SQLite and PostgreSQL; the providers differ only in
/// how a connection opens and how a character id is stored.
/// </summary>
public abstract class SqlSocialStore : ISocialStore
{
    private const string FriendsLoadSql = """
        SELECT f.friend_id, f.friend_name, c.power, c.class_id, c.last_online_utc
        FROM friends f
        LEFT JOIN characters c ON c.id = f.friend_id
        WHERE f.character_id = @id;
        """;

    private const string FriendInsertSql = """
        INSERT INTO friends (character_id, friend_id, friend_name, created_at_utc)
        VALUES (@id, @friend, @name, @created)
        ON CONFLICT (character_id, friend_id) DO UPDATE SET friend_name = excluded.friend_name;
        """;

    private const string FriendDeleteSql = "DELETE FROM friends WHERE (character_id = @a AND friend_id = @b) OR (character_id = @b AND friend_id = @a);";

    private const string GuildsLoadSql = "SELECT guild_id, name, tag, created_at_utc, notice, renown FROM guilds;";

    private const string MembersLoadSql = """
        SELECT m.guild_id, m.character_id, m.character_name, m.rank, c.power, c.class_id, c.last_online_utc, m.joined_at_utc
        FROM guild_members m
        LEFT JOIN characters c ON c.id = m.character_id;
        """;

    private const string GuildUpsertSql = """
        INSERT INTO guilds (guild_id, name, name_key, tag, created_at_utc, notice)
        VALUES (@id, @name, @key, @tag, @created, @notice)
        ON CONFLICT (guild_id) DO UPDATE SET name = excluded.name, name_key = excluded.name_key, tag = excluded.tag, notice = excluded.notice;
        """;

    private const string MembersDeleteSql = "DELETE FROM guild_members WHERE guild_id = @id;";

    private const string MemberInsertSql = """
        INSERT INTO guild_members (character_id, guild_id, character_name, rank, joined_at_utc)
        VALUES (@character, @id, @name, @rank, @joined)
        ON CONFLICT (character_id) DO UPDATE SET guild_id = excluded.guild_id, character_name = excluded.character_name, rank = excluded.rank,
            joined_at_utc = excluded.joined_at_utc;
        """;

    private const string GuildDeleteSql = "DELETE FROM guilds WHERE guild_id = @id;";

    private const string VaultSlotsDeleteSql = "DELETE FROM guild_vault_slots WHERE guild_id = @id;";

    private const string VaultLogDeleteSql = "DELETE FROM guild_vault_log WHERE guild_id = @id;";

    private const string ApplicationsLoadSql = """
        SELECT a.guild_id, a.character_id, a.character_name, a.created_at_utc, c.power, c.class_id
        FROM guild_applications a
        LEFT JOIN characters c ON c.id = a.character_id;
        """;

    private const string ApplicationUpsertSql = """
        INSERT INTO guild_applications (guild_id, character_id, character_name, created_at_utc)
        VALUES (@guild, @character, @name, @created)
        ON CONFLICT (guild_id, character_id) DO UPDATE SET character_name = excluded.character_name, created_at_utc = excluded.created_at_utc;
        """;

    private const string ApplicationDeleteSql = "DELETE FROM guild_applications WHERE guild_id = @guild AND character_id = @character;";

    private const string ApplicationsDeleteByCharacterSql = "DELETE FROM guild_applications WHERE character_id = @character;";

    private const string ApplicationsDeleteByGuildSql = "DELETE FROM guild_applications WHERE guild_id = @guild;";

    /// <inheritdoc/>
    public async Task<IReadOnlyList<FriendRecord>> LoadFriendsAsync(Guid characterId, CancellationToken ct = default)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = this.Command(conn, null, FriendsLoadSql, ("@id", this.IdValue(characterId)));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        List<FriendRecord> friends = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            (ulong power, byte classId, long lastOnlineSec) = await ReadCharacterMetaAsync(reader, 2, 3, 4, ct).ConfigureAwait(false);
            friends.Add(new FriendRecord(ReadId(reader, 0), reader.GetString(1), power, classId, lastOnlineSec));
        }

        return friends;
    }

    /// <inheritdoc/>
    public async Task AddFriendshipAsync(FriendRecord a, FriendRecord b, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        await this.ExecuteAsync(conn, tx, FriendInsertSql, ct, ("@id", this.IdValue(a.FriendId)), ("@friend", this.IdValue(b.FriendId)), ("@name", b.FriendName), ("@created", now)).ConfigureAwait(false);
        await this.ExecuteAsync(conn, tx, FriendInsertSql, ct, ("@id", this.IdValue(b.FriendId)), ("@friend", this.IdValue(a.FriendId)), ("@name", a.FriendName), ("@created", now)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task RemoveFriendshipAsync(Guid a, Guid b, CancellationToken ct = default)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        await this.ExecuteAsync(conn, null, FriendDeleteSql, ct, ("@a", this.IdValue(a)), ("@b", this.IdValue(b))).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<GuildRecord>> LoadGuildsAsync(CancellationToken ct = default)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        Dictionary<Guid, List<GuildMemberRecord>> members = [];
        DbCommand memberCmd = this.Command(conn, null, MembersLoadSql);
        await using (ConfiguredAsyncDisposable memberScope = memberCmd.ConfigureAwait(false))
        {
            DbDataReader reader = await memberCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                Guid guildId = ReadId(reader, 0);
                if (!members.TryGetValue(guildId, out List<GuildMemberRecord>? list))
                {
                    list = [];
                    members[guildId] = list;
                }

                (ulong power, byte classId, long lastOnlineSec) = await ReadCharacterMetaAsync(reader, 4, 5, 6, ct).ConfigureAwait(false);
                list.Add(new GuildMemberRecord(ReadId(reader, 1), reader.GetString(2), (GuildRank)reader.GetInt32(3), power, classId, lastOnlineSec, Convert.ToInt64(reader.GetValue(7), System.Globalization.CultureInfo.InvariantCulture) / 1000L));
            }
        }

        List<GuildRecord> guilds = [];
        DbCommand guildCmd = this.Command(conn, null, GuildsLoadSql);
        await using ConfiguredAsyncDisposable guildScope = guildCmd.ConfigureAwait(false);
        DbDataReader guildReader = await guildCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable guildReaderScope = guildReader.ConfigureAwait(false);
        while (await guildReader.ReadAsync(ct).ConfigureAwait(false))
        {
            Guid id = ReadId(guildReader, 0);
            DateTimeOffset created = DateTimeOffset.FromUnixTimeMilliseconds(guildReader.GetInt64(3));
            string notice = await guildReader.IsDBNullAsync(4, ct).ConfigureAwait(false) ? string.Empty : guildReader.GetString(4);
            guilds.Add(new GuildRecord(id, guildReader.GetString(1), guildReader.GetString(2), created, members.TryGetValue(id, out List<GuildMemberRecord>? list) ? list : [], notice, Convert.ToInt32(guildReader.GetValue(5), System.Globalization.CultureInfo.InvariantCulture)));
        }

        return guilds;
    }

    /// <inheritdoc/>
    public async Task SaveGuildAsync(GuildRecord guild, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(guild);
        object id = this.IdValue(guild.GuildId);
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        await this.ExecuteAsync(conn, tx, GuildUpsertSql, ct, ("@id", id), ("@name", guild.Name), ("@key", guild.Name.ToLowerInvariant()), ("@tag", guild.Tag), ("@created", guild.CreatedUtc.ToUnixTimeMilliseconds()), ("@notice", guild.Notice ?? string.Empty)).ConfigureAwait(false);
        await this.ExecuteAsync(conn, tx, MembersDeleteSql, ct, ("@id", id)).ConfigureAwait(false);
        for (int i = 0; i < guild.Members.Count; i++)
        {
            GuildMemberRecord m = guild.Members[i];
            await this.ExecuteAsync(conn, tx, MemberInsertSql, ct, ("@character", this.IdValue(m.CharacterId)), ("@id", id), ("@name", m.Name), ("@rank", (int)m.Rank), ("@joined", m.JoinedUnixSeconds * 1000L)).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task DeleteGuildAsync(Guid guildId, CancellationToken ct = default)
    {
        object id = this.IdValue(guildId);
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        await this.ExecuteAsync(conn, tx, MembersDeleteSql, ct, ("@id", id)).ConfigureAwait(false);
        await this.ExecuteAsync(conn, tx, ApplicationsDeleteByGuildSql, ct, ("@guild", id)).ConfigureAwait(false);
        await this.ExecuteAsync(conn, tx, VaultSlotsDeleteSql, ct, ("@id", id)).ConfigureAwait(false);
        await this.ExecuteAsync(conn, tx, VaultLogDeleteSql, ct, ("@id", id)).ConfigureAwait(false);
        await this.ExecuteAsync(conn, tx, GuildDeleteSql, ct, ("@id", id)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<GuildApplicationRecord>> LoadGuildApplicationsAsync(CancellationToken ct = default)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = this.Command(conn, null, ApplicationsLoadSql);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        List<GuildApplicationRecord> apps = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            DateTimeOffset created = DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3));
            ulong power = await reader.IsDBNullAsync(4, ct).ConfigureAwait(false)
                ? 100UL
                : (ulong)Math.Max(100L, Convert.ToInt64(reader.GetValue(4), System.Globalization.CultureInfo.InvariantCulture));
            byte classId = await reader.IsDBNullAsync(5, ct).ConfigureAwait(false)
                ? (byte)255
                : (byte)Math.Clamp(Convert.ToInt32(reader.GetValue(5), System.Globalization.CultureInfo.InvariantCulture), 0, 255);
            apps.Add(new GuildApplicationRecord(ReadId(reader, 0), ReadId(reader, 1), reader.GetString(2), created, power, classId));
        }

        return apps;
    }

    /// <inheritdoc/>
    public async Task UpsertGuildApplicationAsync(GuildApplicationRecord application, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(application);
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        await this.ExecuteAsync(
            conn,
            null,
            ApplicationUpsertSql,
            ct,
            ("@guild", this.IdValue(application.GuildId)),
            ("@character", this.IdValue(application.CharacterId)),
            ("@name", application.CharacterName),
            ("@created", application.CreatedUtc.ToUnixTimeMilliseconds())).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task DeleteGuildApplicationAsync(Guid guildId, Guid characterId, CancellationToken ct = default)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        await this.ExecuteAsync(
            conn,
            null,
            ApplicationDeleteSql,
            ct,
            ("@guild", this.IdValue(guildId)),
            ("@character", this.IdValue(characterId))).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task DeleteGuildApplicationsForCharacterAsync(Guid characterId, CancellationToken ct = default)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        await this.ExecuteAsync(conn, null, ApplicationsDeleteByCharacterSql, ct, ("@character", this.IdValue(characterId))).ConfigureAwait(false);
    }

    /// <summary>Opens a connection.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>An open connection the caller disposes.</returns>
    protected abstract Task<DbConnection> OpenAsync(CancellationToken ct);

    /// <summary>Converts an id to the value the provider stores.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The parameter value.</returns>
    protected abstract object IdValue(Guid id);

    private static async Task<(ulong Power, byte ClassId, long LastOnlineUnixSeconds)> ReadCharacterMetaAsync(
        DbDataReader reader,
        int powerOrd,
        int classOrd,
        int lastOnlineOrd,
        CancellationToken ct)
    {
        ulong power = await reader.IsDBNullAsync(powerOrd, ct).ConfigureAwait(false)
            ? 100UL
            : (ulong)Math.Max(100L, Convert.ToInt64(reader.GetValue(powerOrd), System.Globalization.CultureInfo.InvariantCulture));
        byte classId = await reader.IsDBNullAsync(classOrd, ct).ConfigureAwait(false)
            ? (byte)255
            : (byte)Math.Clamp(Convert.ToInt32(reader.GetValue(classOrd), System.Globalization.CultureInfo.InvariantCulture), 0, 255);
        long lastOnlineMs = await reader.IsDBNullAsync(lastOnlineOrd, ct).ConfigureAwait(false)
            ? 0L
            : Math.Max(0L, Convert.ToInt64(reader.GetValue(lastOnlineOrd), System.Globalization.CultureInfo.InvariantCulture));
        return (power, classId, lastOnlineMs > 0L ? lastOnlineMs / 1000L : 0L);
    }

    private static Guid ReadId(DbDataReader reader, int ordinal)
    {
        object value = reader.GetValue(ordinal);
        return value is Guid g ? g : Guid.Parse((string)value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private DbCommand Command(DbConnection conn, DbTransaction? tx, string sql, params (string Name, object Value)[] parameters)
    {
        DbCommand cmd = conn.CreateCommand();
#pragma warning disable CA2100 // SQL is a compile-time constant; values are parameters.
        cmd.CommandText = sql;
#pragma warning restore CA2100
        cmd.Transaction = tx;
        for (int i = 0; i < parameters.Length; i++)
        {
            DbParameter p = cmd.CreateParameter();
            p.ParameterName = parameters[i].Name;
            p.Value = parameters[i].Value;
            _ = cmd.Parameters.Add(p);
        }

        return cmd;
    }

    private async Task ExecuteAsync(DbConnection conn, DbTransaction? tx, string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbCommand cmd = this.Command(conn, tx, sql, parameters);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
