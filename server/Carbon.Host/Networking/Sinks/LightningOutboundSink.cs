// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Contracts.Maps.Environment.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Warnings of lightning (ADR-091).</summary>
internal sealed class LightningOutboundSink : ILightningOutboundSink
{
    private readonly StreamSender _sender;

    public LightningOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendLightningWarning(ulong connectionId, float x, float y, ulong strikeTick)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchLightningWarningAsync(conn, x, y, strikeTick, _sender);
        }
    }

    private static async Task DispatchLightningWarningAsync(IConnection connection, float x, float y, ulong strikeTick, StreamSender sender)
    {
        try
        {
            using PacketScope<LightningWarning> lease = PacketFactory<LightningWarning>.Acquire();
            LightningWarning pkt = lease.Value;
            pkt.X = x;
            pkt.Y = y;
            pkt.StrikeTick = strikeTick;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(LightningWarning), ex);
        }
    }
}
