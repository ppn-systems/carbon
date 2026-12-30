// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;

namespace Carbon.Application.World.Players.Activities;

/// <summary>
/// The connections that only look on, in any world of a host. The worlds write it on their ticks; the gate in front of
/// every command reads it on the network's threads.
/// </summary>
internal sealed class SpectatorRoll
{
    private readonly ConcurrentDictionary<ulong, byte> _connections = new();

    public int Count => _connections.IsEmpty ? 0 : _connections.Count;

    public void Add(ulong connectionId) => _connections[connectionId] = 0;

    public void Remove(ulong connectionId) => _ = _connections.TryRemove(connectionId, out _);

    public bool Contains(ulong connectionId) => !_connections.IsEmpty && _connections.ContainsKey(connectionId);
}
