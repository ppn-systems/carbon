// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Data.Stores.Social;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Social.State;

/// <summary>
/// The friend and guild changes the store does not hold yet (ADR-060). A save leaves the queue only once it ran. One
/// that fails is tried again by the next flush and holds back the later saves about the same guild or character, in the
/// order they were made; other saves go on. It is dropped with an error once it has failed for <see cref="GiveUpAfter"/>.
/// Anyone may enqueue; only one caller drains at a time.
/// </summary>
internal sealed partial class SocialSaveQueue(TimeProvider time)
{
    /// <summary>How long a save may keep failing before it is given up.</summary>
    public static readonly TimeSpan GiveUpAfter = TimeSpan.FromHours(1);

    private readonly ConcurrentQueue<Entry> _incoming = new();

    // Owned by the drain: what was taken from _incoming and is not written yet, oldest first.
    private readonly List<Entry> _pending = [];
    private readonly HashSet<Guid> _held = [];
    private int _count;

    /// <summary>The saves not written and not given up.</summary>
    public int Count => Volatile.Read(ref _count);

    public bool IsEmpty => this.Count == 0;

    /// <summary>Queues a save about one guild or character.</summary>
    public void Enqueue(Func<SocialStores, Task> save, Guid key) => this.Add(new Entry(save, [key]));

    /// <summary>Queues a save about two of them; <paramref name="settled"/> runs once it is written or given up.</summary>
    public void Enqueue(Func<SocialStores, Task> save, Guid first, Guid second, Action? settled = null) =>
        this.Add(new Entry(save, [first, second], settled));

    /// <summary>Queues a guild and its member list, which is also about every member in it.</summary>
    public void EnqueueGuild(GuildRecord guild)
    {
        Guid[] keys = new Guid[guild.Members.Count + 1];
        keys[0] = guild.GuildId;
        for (int i = 0; i < guild.Members.Count; i++)
        {
            keys[i + 1] = guild.Members[i].CharacterId;
        }

        this.Add(new Entry(stores => stores.Guilds.SaveGuildAsync(guild), keys));
    }

    public void Clear()
    {
        _incoming.Clear();
        _pending.Clear();
        _ = Interlocked.Exchange(ref _count, 0);
    }

    /// <summary>Writes every queued save that nothing holds back.</summary>
    /// <param name="stores">The stores that take them; each save picks its own.</param>
    /// <param name="retry">
    /// Whether a save that failed before is tried again. A flush retries; the drain after a command does not, so a store
    /// that is away is not tried again by every command.
    /// </param>
    /// <param name="logger">Where a failed and a dropped save are reported.</param>
    public async Task DrainAsync(SocialStores stores, bool retry, ILogger logger)
    {
        _held.Clear();
        int kept = 0;
        for (int next = 0; ; next++)
        {
            while (_incoming.TryDequeue(out Entry? added))
            {
                _pending.Add(added);
            }

            if (next >= _pending.Count)
            {
                break;
            }

            Entry entry = _pending[next];
            bool waits = _held.Overlaps(entry.Keys) || (!retry && entry.FailedSince is not null);
            if (!waits && await this.TryWriteAsync(entry, stores, logger).ConfigureAwait(false))
            {
                entry.Settled?.Invoke();
                _ = Interlocked.Decrement(ref _count);
                continue;
            }

            _held.UnionWith(entry.Keys);
            _pending[kept++] = entry;
        }

        _pending.RemoveRange(kept, _pending.Count - kept);
    }

    private void Add(Entry entry)
    {
        _ = Interlocked.Increment(ref _count);
        _incoming.Enqueue(entry);
    }

    /// <returns>Whether the save is done with: written, or given up.</returns>
    private async Task<bool> TryWriteAsync(Entry entry, SocialStores stores, ILogger logger)
    {
        try
        {
            await entry.Save(stores).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            DateTimeOffset now = time.GetUtcNow();
            entry.FailedSince ??= now;
            if (now - entry.FailedSince.Value < GiveUpAfter)
            {
                LogRetrying(logger, ex);
                return false;
            }

            LogDropped(logger, ex);
            return true;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A friend or guild save failed; it stays queued.")]
    private static partial void LogRetrying(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Error, Message = "A friend or guild save has failed for an hour and is dropped; the store is behind the server.")]
    private static partial void LogDropped(ILogger logger, Exception ex);

    private sealed class Entry(Func<SocialStores, Task> save, Guid[] keys, Action? settled = null)
    {
        public Func<SocialStores, Task> Save { get; } = save;

        public Guid[] Keys { get; } = keys;

        public Action? Settled { get; } = settled;

        public DateTimeOffset? FailedSince { get; set; }
    }
}
