// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;

namespace Carbon.Infrastructure.Persistence.InMemory;

/// <summary>In-memory <see cref="IChatModerationStore"/> (tests and stores without a database).</summary>
public sealed class InMemoryChatModerationStore : IChatModerationStore
{
    private readonly Dictionary<Guid, ChatModerationRecord> _rows = new();
    private readonly Lock _gate = new();

    /// <inheritdoc/>
    public Task<ChatModerationRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_rows.TryGetValue(characterId, out ChatModerationRecord? row) ? row : null);
        }
    }

    /// <inheritdoc/>
    public Task SaveAsync(ChatModerationRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        lock (_gate)
        {
            _rows[record.CharacterId] = record with { BlockedNames = [.. record.BlockedNames] };
        }

        return Task.CompletedTask;
    }
}
