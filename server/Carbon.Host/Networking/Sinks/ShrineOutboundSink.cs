// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Contracts.Maps.Shrines.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Prayers at shrines (ADR-126).</summary>
internal sealed class ShrineOutboundSink : IShrineOutboundSink
{
    private readonly StreamSender _sender;

    public ShrineOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendShrineChangedEvent(ulong connectionId, ShrinePhase phase, ushort blessingId, int[] tileXs, int[] tileYs)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchShrineChangedEventAsync(conn, phase, blessingId, tileXs, tileYs, _sender);
        }
    }

    private static async Task DispatchShrineChangedEventAsync(
        IConnection connection, ShrinePhase phase, ushort blessingId, int[] tileXs, int[] tileYs, StreamSender sender)
    {
        try
        {
            using PacketScope<ShrineChangedEvent> lease = PacketFactory<ShrineChangedEvent>.Acquire();
            ShrineChangedEvent packet = lease.Value;
            packet.Phase = phase;
            packet.BlessingId = blessingId;
            packet.TileXs = tileXs;
            packet.TileYs = tileYs;
            await StreamSender.WriteAsync(connection, packet).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(ShrineChangedEvent), ex);
        }
    }
}
