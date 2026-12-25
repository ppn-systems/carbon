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
    private const string LoadSql = """
        SELECT blocked_names, muted_until_utc, mute_level
        FROM chat_moderation
        WHERE character_id = @id
        LIMIT 1;
        """;

    private const string UpsertSql = """
        INSERT INTO chat_moderation (character_id, blocked_names, muted_until_utc, mute_level, updated_at_utc)
        VALUES (@id, @blocked, @muted, @level, @updated)
        ON CONFLICT (character_id) DO UPDATE
        SET blocked_names = excluded.blocked_names,
            muted_until_utc = excluded.muted_until_utc,
            mute_level = excluded.mute_level,
            updated_at_utc = excluded.updated_at_utc;
        """;

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlChatModerationStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlChatModerationStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<ChatModerationRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, LoadSql, ("@id", _database.IdValue(characterId)));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        if (!await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return null;
        }

        // One name per line.
        string[] names = reader.GetString(0).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        long mutedMs = reader.GetInt64(1);
        DateTimeOffset muted = mutedMs <= 0 ? DateTimeOffset.MinValue : DateTimeOffset.FromUnixTimeMilliseconds(mutedMs);
        return new ChatModerationRecord(characterId, names, muted, (byte)reader.GetInt32(2));
    }

    /// <inheritdoc/>
    public Task SaveAsync(ChatModerationRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        return _database.ExecuteAsync(
            UpsertSql,
            ct,
            ("@id", _database.IdValue(record.CharacterId)),
            ("@blocked", string.Join('\n', record.BlockedNames)),
            // 0 when never muted.
            ("@muted", record.MutedUntilUtc <= DateTimeOffset.UnixEpoch ? 0L : record.MutedUntilUtc.ToUnixTimeMilliseconds()),
            ("@level", (int)record.MuteLevel),
            // Unix milliseconds on both databases: the column is a number.
            ("@updated", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
    }
}
