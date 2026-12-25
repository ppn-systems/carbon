// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Session;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking;
using Nalix.Framework.Injection;
using Nalix.Network.Connections;

namespace Carbon.Host.Networking;

/// <summary>
/// Tracks live mappings between stream connections (TCP/WebSocket) and their paired
/// authenticated UDP <see cref="DatagramConnection"/> sessions so handlers and world pushes
/// share one canonical logical session identifier.
/// </summary>
internal sealed class SessionTransportRegistry : ISessionTransportRegistry, IConnectionDisconnectPort
{
    private readonly ConcurrentDictionary<ulong, DatagramConnection> _datagramByStreamId = new();
    private volatile IConnectionHub? _hub;
    private Action<ulong>? _onStreamClosed;
    private int _hubSubscribed;

    /// <summary>Configures the callback invoked when a logical stream connection closes.</summary>
    public void ConfigureStreamClosedCallback(Action<ulong> onStreamClosed) =>
        _onStreamClosed = onStreamClosed ?? throw new ArgumentNullException(nameof(onStreamClosed));

    /// <summary>Binds the active connection hub.</summary>
    public void AttachHub(IConnectionHub hub)
    {
        ArgumentNullException.ThrowIfNull(hub);
        _hub = hub;
        if (Interlocked.Exchange(ref _hubSubscribed, 1) == 0)
        {
            hub.ConnectionUnregistered += this.OnConnectionUnregistered;
        }
    }

    /// <summary>Lazily resolves the live connection hub created during <c>ActivateAsync</c>.</summary>
    internal IConnectionHub? ResolveHub()
    {
        IConnectionHub? hub = _hub;
        if (hub is not null)
        {
            return hub;
        }

        hub = InstanceManager.Instance.GetExistingInstance<IConnectionHub>();
        if (hub is not null)
        {
            this.AttachHub(hub);
        }

        return hub;
    }

    /// <inheritdoc/>
    public ulong ResolveLogicalConnectionId(IConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        _ = this.ResolveHub();

        if (connection is DatagramConnection datagram)
        {
            _datagramByStreamId[datagram.StreamConnectionId] = datagram;
            return datagram.StreamConnectionId;
        }

        return connection.ConnectionId;
    }

    /// <summary>
    /// Attempts to find an active authenticated datagram connection associated with <paramref name="streamConnectionId"/>.
    /// </summary>
    public bool TryGetDatagramConnection(ulong streamConnectionId, out DatagramConnection? datagramConnection)
    {
        if (_datagramByStreamId.TryGetValue(streamConnectionId, out DatagramConnection? cached))
        {
            if (!cached.IsDisposed)
            {
                datagramConnection = cached;
                return true;
            }

            _ = _datagramByStreamId.TryRemove(streamConnectionId, out _);
        }

        datagramConnection = null;
        return false;
    }

    /// <summary>Disconnects the stream session identified by <paramref name="streamConnectionId"/> and its paired UDP datagram socket.</summary>
    public void DisconnectSession(ulong streamConnectionId, string reason)
    {
        IConnection? conn = this.ResolveHub()?.GetConnection(streamConnectionId);
        if (conn is not null && !conn.IsDisposed)
        {
            // A stored session carries no identity (ADR-127 D6), so the client of a kicked or banned player cannot pick its
            // signed-in session up again, and its next sign-in is answered.
            conn.Attributes.Clear();
            conn.Disconnect(reason);
        }

        this.DisconnectPairedDatagram(streamConnectionId);
    }

    /// <inheritdoc/>
    public void DisconnectAccount(Guid accountId, ulong keptConnectionId, string reason)
    {
        IConnectionHub? hub = this.ResolveHub();
        if (hub is null)
        {
            return;
        }

        // The hub, not the role tracker: a session taken over from an open connection is signed in and was never registered.
        foreach (IConnection candidate in hub.ListConnections())
        {
            if (candidate is not DatagramConnection && candidate.ConnectionId != keptConnectionId &&
                candidate.TryGetAccountId(out Guid signedIn) && signedIn == accountId)
            {
                this.DisconnectSession(candidate.ConnectionId, reason);
            }
        }
    }

    /// <inheritdoc/>
    public bool IsStreamClosed(ulong streamConnectionId) =>
        this.ResolveHub() is { } hub && hub.GetConnection(streamConnectionId) is null;

    /// <inheritdoc/>
    public void DisconnectPairedDatagram(ulong streamConnectionId)
    {
        if (_datagramByStreamId.TryGetValue(streamConnectionId, out DatagramConnection? cached))
        {
            _ = _datagramByStreamId.TryRemove(streamConnectionId, out _);
            if (!cached.IsDisposed)
            {
                cached.Disconnect("stream_closed");
            }

            return;
        }

        IConnectionHub? hub = this.ResolveHub();
        if (hub is null)
        {
            return;
        }

        foreach (IConnection candidate in hub.ListConnections())
        {
            if (candidate is DatagramConnection dg && dg.StreamConnectionId == streamConnectionId)
            {
                _ = _datagramByStreamId.TryRemove(streamConnectionId, out _);
                if (!dg.IsDisposed)
                {
                    dg.Disconnect("stream_closed");
                }
            }
        }
    }

    /// <summary>
    /// Handles connection teardown notifications from <see cref="IConnectionHub.ConnectionUnregistered"/>.
    /// Returns <see langword="true"/> when the closed connection was a stream session whose world player
    /// should be cleaned up; returns <see langword="false"/> when only the UDP channel closed.
    /// </summary>
    public bool HandleConnectionUnregistered(IConnection closedConnection)
    {
        ArgumentNullException.ThrowIfNull(closedConnection);

        if (closedConnection is DatagramConnection dg)
        {
            if (_datagramByStreamId.TryGetValue(dg.StreamConnectionId, out DatagramConnection? mapped) &&
                ReferenceEquals(mapped, dg))
            {
                _ = _datagramByStreamId.TryRemove(dg.StreamConnectionId, out _);
            }

            return false;
        }

        this.DisconnectPairedDatagram(closedConnection.ConnectionId);
        return true;
    }

    private void OnConnectionUnregistered(IConnection closedConnection)
    {
        if (this.HandleConnectionUnregistered(closedConnection))
        {
            _onStreamClosed?.Invoke(closedConnection.ConnectionId);
        }
    }
}
