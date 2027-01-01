// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks.Combat;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Contracts.Entities.Duels.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Runtime.Networking.Sinks.Combat;

/// <summary>Duels (ADR-084): a status per change and one a second while a duel runs.</summary>
internal sealed class DuelOutboundSink : IDuelOutboundSink
{
    private readonly StreamSender _sender;

    public DuelOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendDuelChangedEvent(ulong connectionId, in DuelStatusSnapshot status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchDuelChangedEventAsync(conn, status, _sender);
        }
    }

    private static async Task DispatchDuelChangedEventAsync(IConnection connection, DuelStatusSnapshot status, StreamSender sender)
    {
        try
        {
            using PacketScope<DuelChangedEvent> lease = PacketFactory<DuelChangedEvent>.Acquire();
            DuelChangedEvent pkt = lease.Value;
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
            sender.Report(nameof(DuelChangedEvent), ex);
        }
    }
}
