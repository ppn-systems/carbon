// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Entities.Duels.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Duels (ADR-084): a status per change and one a second while a duel runs.</summary>
internal sealed class DuelOutboundSink : IDuelOutboundSink
{
    private readonly StreamSender _sender;

    public DuelOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendDuelStatus(ulong connectionId, in DuelStatusSnapshot status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchDuelStatusAsync(conn, status, _sender);
        }
    }

    private static async Task DispatchDuelStatusAsync(IConnection connection, DuelStatusSnapshot status, StreamSender sender)
    {
        try
        {
            using PacketScope<DuelStatus> lease = PacketFactory<DuelStatus>.Acquire();
            DuelStatus pkt = lease.Value;
            pkt.Phase = status.Phase;
            pkt.Result = status.Result;
            pkt.Incoming = status.Incoming;
            pkt.OpponentNetworkId = status.OpponentNetworkId;
            pkt.CenterX = status.CenterX;
            pkt.CenterY = status.CenterY;
            pkt.Radius = status.Radius;
            pkt.TimeLeftMs = status.TimeLeftMs;
            pkt.ReturnMs = status.ReturnMs;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(DuelStatus), ex);
        }
    }
}
