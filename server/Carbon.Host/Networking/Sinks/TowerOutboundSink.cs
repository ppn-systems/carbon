// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Adventures.Towers.S2C;
using Carbon.Handlers.Items;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Tower runs (ADR-095).</summary>
internal sealed class TowerOutboundSink : ITowerOutboundSink
{
    private readonly StreamSender _sender;

    public TowerOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendTowerStatus(ulong connectionId, in TowerStatusSnapshot status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchTowerStatusAsync(conn, status, _sender);
        }
    }

    private static async Task DispatchTowerStatusAsync(IConnection connection, TowerStatusSnapshot status, StreamSender sender)
    {
        try
        {
            using PacketScope<TowerStatus> lease = PacketFactory<TowerStatus>.Acquire();
            TowerStatus packet = lease.Value;
            TowerStatusPackets.Populate(packet, in status);
            await StreamSender.WriteAsync(connection, packet).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(TowerStatus), ex);
        }
    }
}
