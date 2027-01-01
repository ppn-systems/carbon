// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks.Combat;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Adventures.Treasure.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Runtime.Networking.Sinks.Combat;

/// <summary>A player's own treasure hunt (ADR-088).</summary>
internal sealed class TreasureOutboundSink : ITreasureOutboundSink
{
    private readonly StreamSender _sender;

    public TreasureOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendTreasureChangedEvent(ulong connectionId, TreasureEvent treasureEvent, byte tier, int centreX, int centreY, ushort radiusTiles)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchTreasureChangedEventAsync(conn, treasureEvent, tier, centreX, centreY, radiusTiles, _sender);
        }
    }

    private static async Task DispatchTreasureChangedEventAsync(
        IConnection connection, TreasureEvent treasureEvent, byte tier, int centreX, int centreY, ushort radiusTiles, StreamSender sender)
    {
        try
        {
            using PacketScope<TreasureChangedEvent> lease = PacketFactory<TreasureChangedEvent>.Acquire();
            TreasureChangedEvent pkt = lease.Value;
            pkt.Event = treasureEvent;
            pkt.Tier = tier;
            pkt.CentreX = centreX;
            pkt.CentreY = centreY;
            pkt.RadiusTiles = radiusTiles;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(TreasureChangedEvent), ex);
        }
    }
}
