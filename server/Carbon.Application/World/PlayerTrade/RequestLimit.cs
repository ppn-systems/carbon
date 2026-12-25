// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>
/// How many requests one character may send in a window of ticks. Kept by character, so logging off and back on does not
/// reset it. Only touched under the world lock.
/// </summary>
/// <param name="max">Requests a character may send within the window.</param>
/// <param name="windowTicks">The window.</param>
internal sealed class RequestLimit(int max, ulong windowTicks)
{
    /// <summary>Requests one player may send, to trade or to duel, per <see cref="WindowSeconds"/>.</summary>
    public const int PerWindow = 3;

    /// <summary>The window of the limit on requests.</summary>
    public const int WindowSeconds = 60;

    private readonly Dictionary<Guid, Sent> _sent = new(8);

    /// <summary>Gets the number of characters whose requests are still remembered.</summary>
    public int Count => _sent.Count;

    /// <summary>Gets whether <paramref name="character"/> may send none now. Asking costs nothing.</summary>
    public bool IsReached(Guid character, ulong now) =>
        _sent.TryGetValue(character, out Sent? sent) && sent.Count == max && now - sent.Ticks[sent.Next] < windowTicks;

    /// <summary>Counts a request that was sent; only call it when the limit was not reached.</summary>
    public void Record(Guid character, ulong now)
    {
        if (!_sent.TryGetValue(character, out Sent? sent))
        {
            sent = new Sent(max);
            _sent[character] = sent;
        }

        sent.Ticks[sent.Next] = now;
        sent.Next = (sent.Next + 1) % max;
        sent.Count = Math.Min(sent.Count + 1, max);
    }

    /// <summary>Forgets every character whose newest request left the window. Allocation-free.</summary>
    public void Forget(ulong now)
    {
        foreach (KeyValuePair<Guid, Sent> entry in _sent)
        {
            if (now - entry.Value.Ticks[(entry.Value.Next + max - 1) % max] >= windowTicks)
            {
                _ = _sent.Remove(entry.Key);
            }
        }
    }

    // The ticks of the last requests, as a ring: once full, the next one to write is the oldest.
    private sealed class Sent(int size)
    {
        public ulong[] Ticks { get; } = new ulong[size];

        public int Next { get; set; }

        public int Count { get; set; }
    }
}
