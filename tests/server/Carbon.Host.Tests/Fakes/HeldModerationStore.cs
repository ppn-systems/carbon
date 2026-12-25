// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;

namespace Carbon.Host.Tests.Fakes;

/// <summary>A moderation store whose next read or write can be made to wait, and whose writes can fail.</summary>
internal sealed class HeldModerationStore(IChatModerationStore inner) : IChatModerationStore
{
    private TaskCompletionSource? _write;
    private TaskCompletionSource? _read;

    public bool FailWrites { get; set; }

    public bool FailReads { get; set; }

    /// <summary>Holds the next write until the returned source is completed.</summary>
    public TaskCompletionSource HoldNextWrite() => _write = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Holds the next read until the returned source is completed.</summary>
    public TaskCompletionSource HoldNextRead() => _read = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task<ChatModerationRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        if (this.FailReads)
        {
            throw new IOException("the store is down");
        }

        ChatModerationRecord? row = await inner.LoadAsync(characterId, ct).ConfigureAwait(false);
        if (_read is { } held)
        {
            _read = null;
            await held.Task.ConfigureAwait(false);
        }

        return row;
    }

    public async Task SaveAsync(ChatModerationRecord record, CancellationToken ct = default)
    {
        if (_write is { } held)
        {
            _write = null;
            await held.Task.ConfigureAwait(false);
        }

        if (this.FailWrites)
        {
            throw new IOException("the store is down");
        }

        await inner.SaveAsync(record, ct).ConfigureAwait(false);
    }
}
