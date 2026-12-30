// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Chat.Notices;

/// <summary>The offers waiting for an answer and how long each one lasts (ADR-058). Concurrent; it sends nothing.</summary>
internal sealed class ChatOffers(TimeProvider time)
{
    private const int MaxPending = 4096;

    private readonly ConcurrentDictionary<uint, ChatOffer> _pending = new();
    private int _nextId;

    /// <summary>Keeps an offer and returns its id, which is never 0.</summary>
    public uint Open(ulong connectionId, SystemNoticeKind kind, TimeSpan lifetime, Action<bool> onAnswer)
    {
        DateTimeOffset now = time.GetUtcNow();
        if (_pending.Count >= MaxPending)
        {
            this.PruneExpired(now);
        }

        uint id;
        do
        {
            id = unchecked((uint)Interlocked.Increment(ref _nextId));
        }
        while (id == 0U || !_pending.TryAdd(id, new ChatOffer(connectionId, kind, now + lifetime, onAnswer)));

        return id;
    }

    /// <summary>
    /// Takes the offer <paramref name="id"/> of <paramref name="connectionId"/>: an offer is answered once, and only its
    /// own player can answer it. <see langword="false"/> when there is none or it ran out.
    /// </summary>
    public bool TryTake(ulong connectionId, uint id, [NotNullWhen(true)] out ChatOffer? offer) =>
        _pending.TryGetValue(id, out offer) && offer.ConnectionId == connectionId &&
        _pending.TryRemove(id, out _) && time.GetUtcNow() <= offer.ExpiresAt;

    private void PruneExpired(DateTimeOffset now)
    {
        foreach (KeyValuePair<uint, ChatOffer> kvp in _pending)
        {
            if (kvp.Value.ExpiresAt < now)
            {
                _ = _pending.TryRemove(kvp.Key, out _);
            }
        }
    }
}
