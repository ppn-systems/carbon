// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Application.Persistence;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Chat;

/// <summary>
/// The moderation of the characters in chat (ADR-058): reads it, writes it and answers for what the store does not hold
/// yet. A character's entry is kept until the store holds its newest state, so a later read never takes an older row.
/// One write per character runs at a time. A read or a write that failed is tried again after a pause; nobody waits for
/// that, and nothing is written before a read succeeded.
/// </summary>
/// <param name="store">Saved block lists and mutes, or <see langword="null"/> to keep them in memory only.</param>
/// <param name="time">Clock of the pause between two tries.</param>
/// <param name="logger">Store failures.</param>
/// <param name="loaded">Told when a character's saved row was applied.</param>
internal sealed class ChatModerationBook(IChatModerationStore? store, TimeProvider time, ILogger logger, Action<ChatModeration> loaded)
{
    /// <summary>The pause before a store call that failed is tried again.</summary>
    internal static readonly TimeSpan RetryPause = TimeSpan.FromSeconds(5);

    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, Entry> _entries = [];

    /// <summary>Gets the moderation of a character who entered chat, reading it unless that runs or is done.</summary>
    public ChatModeration Open(Guid characterId)
    {
        Entry entry;
        bool read = false;
        lock (_gate)
        {
            entry = this.EntryLocked(characterId);
            entry.Members++;
            if (store is null)
            {
                _ = entry.Moderation.Apply(null);
            }
            else if (!entry.IsLoading && !entry.Moderation.IsLoaded)
            {
                read = entry.IsLoading = true;
            }
        }

        if (read)
        {
            _ = this.LoadAsync(store!, entry);
        }

        return entry.Moderation;
    }

    /// <summary>Lets go of the moderation of a member who left chat.</summary>
    public void Close(ChatModeration moderation)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(moderation.CharacterId, out Entry? entry) && entry.Moderation == moderation)
            {
                entry.Members--;
                this.ForgetLocked(entry);
            }
        }
    }

    /// <summary>
    /// Gets what counts for a character, online or not: what is held here, on top of the saved row when that was not read.
    /// </summary>
    /// <exception cref="Exception">The row had to be read and the store failed.</exception>
    public async Task<ChatModerationRecord> ReadAsync(Guid characterId)
    {
        Entry entry;
        lock (_gate)
        {
            // Held across the read, so what changes meanwhile is not forgotten before it is looked at.
            entry = this.EntryLocked(characterId);
            entry.Readers++;
        }

        try
        {
            ChatModerationRecord? saved = store is null || entry.Moderation.IsLoaded
                ? null
                : await store.LoadAsync(characterId).ConfigureAwait(false);
            return entry.Moderation.Over(saved);
        }
        finally
        {
            lock (_gate)
            {
                entry.Readers--;
                this.ForgetLocked(entry);
            }
        }
    }

    /// <summary>Writes a character's changes, when the saved row was read.</summary>
    /// <returns>A task that completes once a write of them was tried, or at once while a failed one waits.</returns>
    public Task SaveAsync(ChatModeration moderation)
    {
        // Changes made before the row was read are written by the read.
        if (store is null || !moderation.IsLoaded)
        {
            return Task.CompletedTask;
        }

        Entry? entry;
        TaskCompletionSource attempt;
        lock (_gate)
        {
            if (!moderation.HasUnsavedChanges)
            {
                return Task.CompletedTask;
            }

            if (!_entries.TryGetValue(moderation.CharacterId, out entry))
            {
                _entries[moderation.CharacterId] = entry = new Entry(moderation);
            }

            if (entry.Moderation != moderation || entry.IsPausing)
            {
                return Task.CompletedTask;
            }

            attempt = entry.NextAttempt ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
            if (entry.IsWriting)
            {
                return attempt.Task;
            }

            entry.IsWriting = true;
        }

        _ = this.WriteAsync(store, entry);
        return attempt.Task;
    }

    private async Task WriteAsync(IChatModerationStore to, Entry entry)
    {
        ChatModeration moderation = entry.Moderation;
        bool done = false;
        while (!done)
        {
            TaskCompletionSource? attempt;
            lock (_gate)
            {
                attempt = entry.NextAttempt;
                entry.NextAttempt = null;
            }

            bool written = false;
            try
            {
                ChatModerationRecord record = moderation.ToRecord(out long revision)!;
                await to.SaveAsync(record).ConfigureAwait(false);
                moderation.MarkStored(revision);
                written = true;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                logger.StoreFailed(ex, "Chat moderation", moderation.CharacterId);
            }

            TaskCompletionSource? later = null;
            lock (_gate)
            {
                done = written && !moderation.HasUnsavedChanges;
                entry.IsPausing = !written;
                if (done || !written)
                {
                    later = entry.NextAttempt;
                    entry.NextAttempt = null;
                }

                if (done)
                {
                    entry.IsWriting = false;
                    this.ForgetLocked(entry);
                }
            }

            _ = attempt?.TrySetResult();
            _ = later?.TrySetResult();
            if (!written)
            {
                await Task.Delay(RetryPause, time).ConfigureAwait(false);
                lock (_gate)
                {
                    entry.IsPausing = false;
                }
            }
        }
    }

    private async Task LoadAsync(IChatModerationStore from, Entry entry)
    {
        ChatModeration moderation = entry.Moderation;
        bool write;
        while (true)
        {
            try
            {
                write = moderation.Apply(await from.LoadAsync(moderation.CharacterId).ConfigureAwait(false));
                break;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                logger.StoreFailed(ex, "Chat moderation", moderation.CharacterId);
            }

            lock (_gate)
            {
                // Nobody left to protect and nothing to write: the next entry reads again.
                if (entry.Members == 0 && !moderation.HasUnsavedChanges)
                {
                    entry.IsLoading = false;
                    this.ForgetLocked(entry);
                    return;
                }
            }

            await Task.Delay(RetryPause, time).ConfigureAwait(false);
        }

        loaded(moderation);
        if (write)
        {
            await this.SaveAsync(moderation).ConfigureAwait(false);
        }

        lock (_gate)
        {
            entry.IsLoading = false;
            this.ForgetLocked(entry);
        }
    }

    private Entry EntryLocked(Guid characterId)
    {
        if (!_entries.TryGetValue(characterId, out Entry? entry))
        {
            _entries[characterId] = entry = new Entry(new ChatModeration(characterId));
        }

        return entry;
    }

    // Kept while somebody uses it, and while the store does not hold its changes.
    private void ForgetLocked(Entry entry)
    {
        if (entry.Members == 0 && entry.Readers == 0 && !entry.IsLoading && !entry.IsWriting &&
            (store is null || !entry.Moderation.HasUnsavedChanges))
        {
            _ = _entries.Remove(entry.Moderation.CharacterId);
        }
    }

    private sealed class Entry(ChatModeration moderation)
    {
        public ChatModeration Moderation { get; } = moderation;

        public int Members { get; set; }

        public int Readers { get; set; }

        public bool IsLoading { get; set; }

        public bool IsWriting { get; set; }

        /// <summary>Gets or sets whether a write failed and the next one waits for the pause.</summary>
        public bool IsPausing { get; set; }

        /// <summary>Gets or sets what completes when the next write was tried.</summary>
        public TaskCompletionSource? NextAttempt { get; set; }
    }
}
