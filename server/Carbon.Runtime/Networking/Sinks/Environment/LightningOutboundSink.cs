// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks.Environment;
using Carbon.Contracts.Maps.Environment.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Runtime.Networking.Sinks.Environment;

/// <summary>Warnings of lightning (ADR-091).</summary>
internal sealed class LightningOutboundSink : ILightningOutboundSink
{
    private readonly StreamSender _sender;

    public LightningOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendLightningWarningEvent(ulong connectionId, float x, float y, ulong strikeTick)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchLightningWarningEventAsync(conn, x, y, strikeTick, _sender);
        }
    }

    private static async Task DispatchLightningWarningEventAsync(IConnection connection, float x, float y, ulong strikeTick, StreamSender sender)
    {
        try
        {
            using PacketScope<LightningWarningEvent> lease = PacketFactory<LightningWarningEvent>.Acquire();
            LightningWarningEvent pkt = lease.Value;
            pkt.X = x;
            pkt.Y = y;
            pkt.StrikeTick = strikeTick;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(LightningWarningEvent), ex);
        }
    }
}
