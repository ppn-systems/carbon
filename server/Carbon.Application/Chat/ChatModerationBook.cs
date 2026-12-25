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
/// Reads and writes the moderation of the characters in chat (ADR-058). A read that failed is tried again after a pause,
/// also for a character who left with changes; nothing is written before a read succeeded.
/// </summary>
/// <param name="store">Saved block lists and mutes, or <see langword="null"/> to keep them in memory only.</param>
/// <param name="time">Clock of the pause between two reads.</param>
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
        Entry? entry;
        bool isNew;
        lock (_gate)
        {
            isNew = !_entries.TryGetValue(characterId, out entry);
            entry ??= new Entry(new ChatModeration(characterId));
            entry.Members++;
            if (isNew)
            {
                _entries[characterId] = entry;
                entry.IsLoading = store is not null;
                if (store is null)
                {
                    _ = entry.Moderation.Apply(null);
                }
            }
        }

        if (isNew && store is not null)
        {
            _ = this.LoadAsync(store, entry);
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

    /// <summary>Writes a character's row, when the saved one was read.</summary>
    public async Task SaveAsync(ChatModeration moderation)
    {
        if (store is null || moderation.ToRecord() is not { } record)
        {
            return;
        }

        try
        {
            await store.SaveAsync(record).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.StoreFailed(ex, "Chat moderation", moderation.CharacterId);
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

    // Kept while a member is in chat, and while a read still has changes to carry to the store.
    private void ForgetLocked(Entry entry)
    {
        if (entry.Members == 0 && !entry.IsLoading)
        {
            _ = _entries.Remove(entry.Moderation.CharacterId);
        }
    }

    private sealed class Entry(ChatModeration moderation)
    {
        public ChatModeration Moderation { get; } = moderation;

        public int Members { get; set; }

        public bool IsLoading { get; set; }
    }
}
