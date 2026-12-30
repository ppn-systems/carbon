// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;

namespace Carbon.Host.Tests.Fakes;

/// <summary>A real in-memory <see cref="CarbonDatabase"/> whose moderation reads/writes can be held and failed.</summary>
internal sealed class HeldModerationStore : IDisposable
{
    private readonly CarbonDatabase _db;
    private TaskCompletionSource? _write;
    private TaskCompletionSource? _read;

    public HeldModerationStore(CarbonDatabase? db = null)
    {
        _db = db ?? CarbonDatabase.CreateInMemory();
        _db.BeforeReadHook = () =>
        {
            if (this.FailReads)
            {
                throw new IOException("the store is down");
            }
        };
        _db.AsyncReadGate = async ct =>
        {
            if (_read is { } held)
            {
                _read = null;
                await held.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };
        _db.BeforeWriteHook = (_, _) =>
        {
            if (this.FailWrites)
            {
                throw new IOException("the store is down");
            }
        };
        _db.AsyncWriteGate = async (_, _, ct) =>
        {
            if (_write is { } held)
            {
                _write = null;
                await held.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };
    }

    public ChatModerationStore Store => _db.ChatModeration;

    public bool FailWrites { get; set; }

    public bool FailReads { get; set; }

    /// <summary>Holds the next write until the returned source is completed.</summary>
    public TaskCompletionSource HoldNextWrite() => _write = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Holds the next read until the returned source is completed.</summary>
    public TaskCompletionSource HoldNextRead() => _read = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<ChatModerationRecord?> LoadAsync(Guid characterId, CancellationToken ct = default) =>
        _db.ChatModeration.LoadAsync(characterId, ct);

    public Task SaveAsync(ChatModerationRecord record, CancellationToken ct = default) =>
        _db.ChatModeration.SaveAsync(record, ct);

    public void Dispose() => _db.Dispose();
}
