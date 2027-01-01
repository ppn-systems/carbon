// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks.Combat;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Contracts.Adventures.Rifts.S2C;
using Carbon.Handlers.Adventures;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Hosting.Networking.Sinks.Combat;

/// <summary>Rift offers and runs (ADR-106).</summary>
internal sealed class RiftOutboundSink : IRiftOutboundSink
{
    private readonly StreamSender _sender;

    public RiftOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendRiftChangedEvent(ulong connectionId, in RiftStatusSnapshot status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchRiftChangedEventAsync(conn, status, _sender);
        }
    }

    private static async Task DispatchRiftChangedEventAsync(IConnection connection, RiftStatusSnapshot status, StreamSender sender)
    {
        try
        {
            using PacketScope<RiftChangedEvent> lease = PacketFactory<RiftChangedEvent>.Acquire();
            RiftChangedEvent packet = lease.Value;
            RiftStatusPackets.Populate(packet, in status);
            await StreamSender.WriteAsync(connection, packet).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(RiftChangedEvent), ex);
        }
    }
}
