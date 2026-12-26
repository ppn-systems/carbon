// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Friend lists over plain ADO.NET (ADR-060; table <c>friends</c>), the same SQL on SQLite and PostgreSQL.</summary>
public sealed class SqlFriendStore : IFriendStore
{
    private const string FriendsLoadSql = """
        SELECT f.friend_id, f.friend_name, c.power, c.class_id, c.last_online_ms
        FROM friends f
        LEFT JOIN characters c ON c.id = f.friend_id
        WHERE f.character_id = @id;
        """;

    private const string FriendInsertSql = """
        INSERT INTO friends (character_id, friend_id, friend_name)
        VALUES (@id, @friend, @name)
        ON CONFLICT (character_id, friend_id) DO UPDATE SET friend_name = excluded.friend_name;
        """;

    private const string FriendDeleteSql = "DELETE FROM friends WHERE (character_id = @a AND friend_id = @b) OR (character_id = @b AND friend_id = @a);";

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlFriendStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlFriendStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<FriendRecord>> LoadFriendsAsync(Guid characterId, CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, FriendsLoadSql, ("@id", _database.IdValue(characterId)));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        List<FriendRecord> friends = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            (ulong power, byte classId, long lastOnlineSec) = CharacterStandingColumns.Read(reader, 2, 3, 4);
            friends.Add(new FriendRecord(SqlStatements.ReadId(reader, 0), reader.GetString(1), power, classId, lastOnlineSec));
        }

        return friends;
    }

    /// <inheritdoc/>
    public async Task AddFriendshipAsync(FriendRecord a, FriendRecord b, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        await SqlStatements.ExecuteAsync(conn, tx, FriendInsertSql, ct, ("@id", _database.IdValue(a.FriendId)), ("@friend", _database.IdValue(b.FriendId)), ("@name", b.FriendName)).ConfigureAwait(false);
        await SqlStatements.ExecuteAsync(conn, tx, FriendInsertSql, ct, ("@id", _database.IdValue(b.FriendId)), ("@friend", _database.IdValue(a.FriendId)), ("@name", a.FriendName)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task RemoveFriendshipAsync(Guid a, Guid b, CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        await SqlStatements.ExecuteAsync(conn, null, FriendDeleteSql, ct, ("@a", _database.IdValue(a)), ("@b", _database.IdValue(b))).ConfigureAwait(false);
    }
}
