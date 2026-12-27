// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Adventures.Defence.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Base defence battles (ADR-096).</summary>
internal sealed class DefenceOutboundSink : IDefenceOutboundSink
{
    private readonly StreamSender _sender;

    public DefenceOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendDefenceChangedEvent(ulong connectionId, in DefenceSnapshot status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchDefenceChangedEventAsync(conn, status, _sender);
        }
    }

    private static async Task DispatchDefenceChangedEventAsync(IConnection connection, DefenceSnapshot status, StreamSender sender)
    {
        try
        {
            using PacketScope<DefenceChangedEvent> lease = PacketFactory<DefenceChangedEvent>.Acquire();
            DefenceChangedEvent pkt = lease.Value;
            pkt.Phase = status.Phase;
            pkt.PostTileX = status.PostTileX;
            pkt.PostTileY = status.PostTileY;
            pkt.Wave = status.Wave;
            pkt.WaveCount = status.WaveCount;
            pkt.MonstersLeft = status.MonstersLeft;
            pkt.PostDurability = status.PostDurability;
            pkt.Seconds = status.Seconds;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(DefenceChangedEvent), ex);
        }
    }
}
