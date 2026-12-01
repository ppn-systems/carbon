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
    private const string FriendsLoadSql = "SELECT friend_id, friend_name FROM friends WHERE character_id = @id;";

    private const string FriendInsertSql = """
        INSERT INTO friends (character_id, friend_id, friend_name, created_at_utc)
        VALUES (@id, @friend, @name, @created)
        ON CONFLICT (character_id, friend_id) DO UPDATE SET friend_name = excluded.friend_name;
        """;

    private const string FriendDeleteSql = "DELETE FROM friends WHERE (character_id = @a AND friend_id = @b) OR (character_id = @b AND friend_id = @a);";

    private const string GuildsLoadSql = "SELECT guild_id, name, tag, created_at_utc FROM guilds;";

    private const string MembersLoadSql = "SELECT guild_id, character_id, character_name, rank FROM guild_members;";

    private const string GuildUpsertSql = """
        INSERT INTO guilds (guild_id, name, name_key, tag, created_at_utc)
        VALUES (@id, @name, @key, @tag, @created)
        ON CONFLICT (guild_id) DO UPDATE SET name = excluded.name, name_key = excluded.name_key, tag = excluded.tag;
        """;

    private const string MembersDeleteSql = "DELETE FROM guild_members WHERE guild_id = @id;";

    private const string MemberInsertSql = """
        INSERT INTO guild_members (character_id, guild_id, character_name, rank)
        VALUES (@character, @id, @name, @rank)
        ON CONFLICT (character_id) DO UPDATE SET guild_id = excluded.guild_id, character_name = excluded.character_name, rank = excluded.rank;
        """;

    private const string GuildDeleteSql = "DELETE FROM guilds WHERE guild_id = @id;";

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
            friends.Add(new FriendRecord(ReadId(reader, 0), reader.GetString(1)));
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

                list.Add(new GuildMemberRecord(ReadId(reader, 1), reader.GetString(2), (GuildRank)reader.GetInt32(3)));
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
            guilds.Add(new GuildRecord(id, guildReader.GetString(1), guildReader.GetString(2), created, members.TryGetValue(id, out List<GuildMemberRecord>? list) ? list : []));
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
        await this.ExecuteAsync(conn, tx, GuildUpsertSql, ct, ("@id", id), ("@name", guild.Name), ("@key", guild.Name.ToLowerInvariant()), ("@tag", guild.Tag), ("@created", guild.CreatedUtc.ToUnixTimeMilliseconds())).ConfigureAwait(false);
        await this.ExecuteAsync(conn, tx, MembersDeleteSql, ct, ("@id", id)).ConfigureAwait(false);
        for (int i = 0; i < guild.Members.Count; i++)
        {
            GuildMemberRecord m = guild.Members[i];
            await this.ExecuteAsync(conn, tx, MemberInsertSql, ct, ("@character", this.IdValue(m.CharacterId)), ("@id", id), ("@name", m.Name), ("@rank", (int)m.Rank)).ConfigureAwait(false);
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
        await this.ExecuteAsync(conn, tx, GuildDeleteSql, ct, ("@id", id)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Opens a connection.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>An open connection the caller disposes.</returns>
    protected abstract Task<DbConnection> OpenAsync(CancellationToken ct);

    /// <summary>Converts an id to the value the provider stores.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The parameter value.</returns>
    protected abstract object IdValue(Guid id);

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
