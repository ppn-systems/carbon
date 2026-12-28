// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;

namespace Carbon.Application.World.Players;

/// <summary>
/// The connections that only look on, in any world of a host. The worlds write it on their ticks; the gate in front of
/// every command reads it on the network's threads.
/// </summary>
internal sealed class SpectatorRoll
{
    private readonly ConcurrentDictionary<ulong, Guid> _connections = new();

    public void Add(ulong connectionId, Guid accountId) => _connections[connectionId] = accountId;

    public void Remove(ulong connectionId) => _ = _connections.TryRemove(connectionId, out _);

    public bool Contains(ulong connectionId) => !_connections.IsEmpty && _connections.ContainsKey(connectionId);

    /// <summary>Whether a character of <paramref name="accountId"/> is looking on.</summary>
    public bool Holds(Guid accountId)
    {
        if (_connections.IsEmpty)
        {
            return false;
        }

        foreach (System.Collections.Generic.KeyValuePair<ulong, Guid> looking in _connections)
        {
            if (looking.Value == accountId)
            {
                return true;
            }
        }

        return false;
    }
}
