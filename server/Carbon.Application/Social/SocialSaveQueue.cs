// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Social;

/// <summary>
/// The friend and guild changes the store does not hold yet, written in the order they were made (ADR-060). A save leaves
/// the queue only once it ran; one that fails stays at the head and is tried again by the next flush, and after
/// <see cref="MaxAttempts"/> tries it is dropped with an error. Anyone may enqueue; only one caller drains at a time.
/// </summary>
internal sealed partial class SocialSaveQueue
{
    /// <summary>The tries a save gets before it is given up.</summary>
    public const int MaxAttempts = 5;

    private readonly ConcurrentQueue<Entry> _entries = new();

    public bool IsEmpty => _entries.IsEmpty;

    public void Enqueue(Func<ISocialStore, Task> save) => _entries.Enqueue(new Entry(save));

    public void Clear() => _entries.Clear();

    /// <summary>Writes the queued saves until the queue is empty or one fails.</summary>
    /// <param name="store">The store that takes them.</param>
    /// <param name="retry">
    /// Whether a save that failed before is tried again. A flush retries; the drain after a command does not, so a short
    /// outage does not use up the tries of a save.
    /// </param>
    /// <param name="logger">Where a failed and a dropped save are reported.</param>
    public async Task DrainAsync(ISocialStore store, bool retry, ILogger logger)
    {
        while (_entries.TryPeek(out Entry? entry) && (retry || entry.Failures == 0))
        {
            try
            {
                await entry.Save(store).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                if (++entry.Failures < MaxAttempts)
                {
                    LogRetrying(logger, entry.Failures, ex);
                    return;
                }

                LogDropped(logger, MaxAttempts, ex);
            }

            _ = _entries.TryDequeue(out _);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A friend or guild save failed (try {Attempt}); it stays queued.")]
    private static partial void LogRetrying(ILogger logger, int attempt, Exception ex);

    [LoggerMessage(Level = LogLevel.Error, Message = "A friend or guild save failed {Attempts} times and is dropped; the store is behind the server.")]
    private static partial void LogDropped(ILogger logger, int attempts, Exception ex);

    private sealed class Entry(Func<ISocialStore, Task> save)
    {
        public Func<ISocialStore, Task> Save { get; } = save;

        public int Failures { get; set; }
    }
}
