// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Npgsql;
using NpgsqlTypes;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of chat block lists and mutes (<c>chat_moderation</c>, ADR-058).</summary>
public sealed class PostgresChatModerationStore : IChatModerationStore
{
    private readonly NpgsqlDataSource _dataSource;

    /// <summary>Initializes a new instance of the <see cref="PostgresChatModerationStore"/> class.</summary>
    /// <param name="dataSource">Npgsql data source.</param>
    public PostgresChatModerationStore(NpgsqlDataSource dataSource) =>
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

    /// <inheritdoc/>
    public async Task<ChatModerationRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        NpgsqlCommand cmd = new(PersistenceStoreSql.ChatModerationLoadSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Uuid) { Value = characterId });
        return await PersistenceStoreSql.ReadChatModerationAsync(cmd, characterId, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task SaveAsync(ChatModerationRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        NpgsqlCommand cmd = new(PersistenceStoreSql.ChatModerationUpsertSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Uuid) { Value = record.CharacterId });
        _ = cmd.Parameters.Add(new NpgsqlParameter("blocked", NpgsqlDbType.Text) { Value = PersistenceStoreSql.JoinBlockedNames(record.BlockedNames) });
        _ = cmd.Parameters.Add(new NpgsqlParameter("muted", NpgsqlDbType.Bigint) { Value = PersistenceStoreSql.ToMutedUntilColumn(record.MutedUntilUtc) });
        _ = cmd.Parameters.Add(new NpgsqlParameter("level", NpgsqlDbType.Integer) { Value = (int)record.MuteLevel });
        _ = cmd.Parameters.Add(new NpgsqlParameter("updated", NpgsqlDbType.Bigint) { Value = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
