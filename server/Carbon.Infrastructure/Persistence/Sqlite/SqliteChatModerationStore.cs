// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of chat block lists and mutes (<c>chat_moderation</c>, ADR-058).</summary>
public sealed class SqliteChatModerationStore : IChatModerationStore
{
    private readonly SqliteConnectionFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="SqliteChatModerationStore"/> class.</summary>
    /// <param name="factory">SQLite connection factory.</param>
    public SqliteChatModerationStore(SqliteConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    public async Task<ChatModerationRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(PersistenceStoreSql.ChatModerationLoadSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@id", characterId.ToString("D"));
        return await PersistenceStoreSql.ReadChatModerationAsync(cmd, characterId, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task SaveAsync(ChatModerationRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        SqliteCommand cmd = new(PersistenceStoreSql.ChatModerationUpsertSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@id", record.CharacterId.ToString("D"));
        _ = cmd.Parameters.AddWithValue("@blocked", PersistenceStoreSql.JoinBlockedNames(record.BlockedNames));
        _ = cmd.Parameters.AddWithValue("@muted", PersistenceStoreSql.ToMutedUntilColumn(record.MutedUntilUtc));
        _ = cmd.Parameters.AddWithValue("@level", (int)record.MuteLevel);
        _ = cmd.Parameters.AddWithValue("@updated", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
