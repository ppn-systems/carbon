// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Chat block lists and mutes in SQL (table <c>chat_moderation</c>, ADR-058).</summary>
public sealed class SqlChatModerationStore : IChatModerationStore
{
    private const string LoadSql = """
        SELECT blocked_names, muted_until_ms, mute_level
        FROM chat_moderation
        WHERE character_id = @id
        LIMIT 1;
        """;

    private const string UpsertSql = """
        INSERT INTO chat_moderation (character_id, blocked_names, muted_until_ms, mute_level)
        VALUES (@id, @blocked, @muted, @level)
        ON CONFLICT (character_id) DO UPDATE
        SET blocked_names = excluded.blocked_names,
            muted_until_ms = excluded.muted_until_ms,
            mute_level = excluded.mute_level;
        """;

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlChatModerationStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlChatModerationStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public Task<ChatModerationRecord?> LoadAsync(Guid characterId, CancellationToken ct = default) =>
        _database.FirstAsync<ChatModerationRecord>(
            LoadSql,
            reader =>
            {
                // One name per line.
                string[] names = reader.GetString(0).Split('\n', StringSplitOptions.RemoveEmptyEntries);
                long mutedMs = reader.Number(1);
                DateTimeOffset muted = mutedMs <= 0 ? DateTimeOffset.MinValue : DateTimeOffset.FromUnixTimeMilliseconds(mutedMs);
                return new ChatModerationRecord(characterId, names, muted, (byte)reader.Number(2));
            },
            ct,
            ("@id", _database.IdValue(characterId)));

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
            ("@level", (int)record.MuteLevel));
    }
}
