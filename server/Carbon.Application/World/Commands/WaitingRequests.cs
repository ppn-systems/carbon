// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Carbon.Application.World.Commands;

/// <summary>
/// How many requests each connection has waiting for the tick, and the limit on it (ADR-017 D4). Every queue has a count of
/// its own. Lock-free: places are taken on network threads and given back by the tick.
/// </summary>
internal sealed class WaitingRequests
{
    /// <summary>Requests one connection may have waiting in one queue.</summary>
    public const int Limit = 16;

    private readonly ConcurrentDictionary<ulong, int> _byConnection = new();

    /// <summary>Takes a place for <paramref name="connectionId"/>; <see langword="false"/> when all are taken.</summary>
    public bool TryTake(ulong connectionId)
    {
        int waiting = _byConnection.AddOrUpdate(connectionId, 1, static (_, count) => count + 1);
        if (waiting <= Limit)
        {
            return true;
        }

        this.Release(connectionId);
        return false;
    }

    /// <summary>Gives back one place, and forgets a connection that has none left taken.</summary>
    public void Release(ulong connectionId)
    {
        while (_byConnection.TryGetValue(connectionId, out int current))
        {
            if (current <= 1)
            {
                if (_byConnection.TryRemove(new KeyValuePair<ulong, int>(connectionId, current)))
                {
                    return;
                }
            }
            else if (_byConnection.TryUpdate(connectionId, current - 1, current))
            {
                return;
            }
        }
    }
}
