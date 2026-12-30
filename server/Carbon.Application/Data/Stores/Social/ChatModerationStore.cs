// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Application.Data.Tables.Social;

namespace Carbon.Application.Data.Stores.Social;

/// <summary>Chat block lists and mutes over <c>Nalix.Database</c> (table <c>chat_moderation</c>, ADR-058).</summary>
public sealed class ChatModerationStore
{
    private readonly CarbonDatabase _database;

    internal ChatModerationStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads moderation state for <paramref name="characterId"/>.</summary>
    public Task<ChatModerationRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return _database.ReadAsync<Guid, ChatModerationRecord?>(characterId, static (snap, id) =>
        {
            if (!snap.TryFindByKey<Guid, ChatModeration>(id, out ChatModeration row))
            {
                return null;
            }

            string[] names = row.BlockedNames.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            DateTimeOffset muted = row.MutedUntilMs <= 0
                ? DateTimeOffset.MinValue
                : DateTimeOffset.FromUnixTimeMilliseconds(row.MutedUntilMs);
            return new ChatModerationRecord(id, names, muted, row.MuteLevel);
        }, ct);
    }

    /// <summary>Upserts moderation state.</summary>
    public Task SaveAsync(ChatModerationRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        return _database.WriteAsync("chat_moderation", "UPSERT", record, static (tx, r) =>
        {
            tx.Table<Guid, ChatModeration>().Upsert(new ChatModeration
            {
                CharacterId = r.CharacterId,
                BlockedNames = string.Join('\n', r.BlockedNames),
                MutedUntilMs = r.MutedUntilUtc <= DateTimeOffset.UnixEpoch ? 0L : r.MutedUntilUtc.ToUnixTimeMilliseconds(),
                MuteLevel = r.MuteLevel,
            });
        }, ct);
    }
}
