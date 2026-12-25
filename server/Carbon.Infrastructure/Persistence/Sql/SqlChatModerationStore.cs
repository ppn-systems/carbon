// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Chat block lists and mutes in SQL (table <c>chat_moderation</c>, ADR-058).</summary>
public sealed class SqlChatModerationStore : IChatModerationStore
{
    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlChatModerationStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlChatModerationStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<ChatModerationRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, PersistenceStoreSql.ChatModerationLoadSql, ("@id", _database.IdValue(characterId)));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        return await PersistenceStoreSql.ReadChatModerationAsync(cmd, characterId, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task SaveAsync(ChatModerationRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        return _database.ExecuteAsync(
            PersistenceStoreSql.ChatModerationUpsertSql,
            ct,
            ("@id", _database.IdValue(record.CharacterId)),
            ("@blocked", PersistenceStoreSql.JoinBlockedNames(record.BlockedNames)),
            ("@muted", PersistenceStoreSql.ToMutedUntilColumn(record.MutedUntilUtc)),
            ("@level", (int)record.MuteLevel),
            // Unix milliseconds on both databases: the column is a number.
            ("@updated", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
    }
}
