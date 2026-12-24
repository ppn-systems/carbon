// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Nalix.Abstractions.Networking;
using Nalix.Framework.Injection;
using Nalix.Network.Connections;

namespace Carbon.LoadBots;

/// <summary>Adds up the bytes of the host's connections and counts the sessions it sees close.</summary>
internal sealed class TrafficMeter
{
    private long _sent;
    private long _received;
    private int _closedSessions;
    private IConnectionHub? _hub;

    public bool HasPlayers => _hub is { } hub && hub.Count > 0;

    /// <summary>The hub exists only once the host has built its network app, so this waits for it.</summary>
    public async Task AttachAsync(CancellationToken ct)
    {
        IConnectionHub? hub = InstanceManager.Instance.GetExistingInstance<IConnectionHub>();
        while (hub is null)
        {
            await Task.Delay(50, ct).ConfigureAwait(false);
            hub = InstanceManager.Instance.GetExistingInstance<IConnectionHub>();
        }

        hub.ConnectionUnregistered += this.OnClosed;
        _hub = hub;
    }

    /// <summary>The totals so far: closed connections and the ones still open.</summary>
    public (long Sent, long Received, int ClosedSessions) Total()
    {
        long sent = Interlocked.Read(ref _sent);
        long received = Interlocked.Read(ref _received);
        if (_hub is { } hub)
        {
            foreach (IConnection connection in hub.ListConnections())
            {
                if (connection is IConnectionTrafficMetrics traffic)
                {
                    sent += traffic.BytesSent;
                    received += traffic.BytesReceived;
                }
            }
        }

        return (sent, received, Volatile.Read(ref _closedSessions));
    }

    private void OnClosed(IConnection connection)
    {
        if (connection is IConnectionTrafficMetrics traffic)
        {
            _ = Interlocked.Add(ref _sent, traffic.BytesSent);
            _ = Interlocked.Add(ref _received, traffic.BytesReceived);
        }

        if (connection is not DatagramConnection)
        {
            _ = Interlocked.Increment(ref _closedSessions);
        }
    }
}
