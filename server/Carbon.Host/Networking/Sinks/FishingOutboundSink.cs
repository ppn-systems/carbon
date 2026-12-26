// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>A player's own cast (ADR-083).</summary>
internal sealed class FishingOutboundSink : IFishingOutboundSink
{
    private readonly StreamSender _sender;

    public FishingOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendFishingStatus(ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchFishingStatusAsync(conn, phase, tileX, tileY, itemId, _sender);
        }
    }

    private static async Task DispatchFishingStatusAsync(IConnection connection, FishingPhase phase, int tileX, int tileY, uint itemId, StreamSender sender)
    {
        try
        {
            using PacketScope<FishingStatus> lease = PacketFactory<FishingStatus>.Acquire();
            FishingStatus pkt = lease.Value;
            pkt.Phase = phase;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            pkt.ItemId = (ushort)itemId;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(FishingStatus), ex);
        }
    }
}
