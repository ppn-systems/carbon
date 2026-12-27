// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Fishing.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Casts, to their angler (ADR-083) and to those who see them (ADR-153).</summary>
internal sealed class FishingOutboundSink : IFishingOutboundSink
{
    private readonly StreamSender _sender;

    public FishingOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendFishingChangedEvent(ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchFishingChangedEventAsync(conn, phase, tileX, tileY, itemId, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendAnglerSeenEvent(ReadOnlySpan<ulong> recipientConnectionIds, ulong networkId, SeenCast cast, int tileX, int tileY, ushort itemId)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchAnglerSeenEventAsync(targets!, networkId, cast, tileX, tileY, itemId, _sender);
        }
    }

    private static async Task DispatchAnglerSeenEventAsync(
        List<IConnection> targets, ulong networkId, SeenCast cast, int tileX, int tileY, ushort itemId, StreamSender sender)
    {
        try
        {
            using PacketScope<AnglerSeenEvent> lease = PacketFactory<AnglerSeenEvent>.Acquire();
            AnglerSeenEvent pkt = lease.Value;
            pkt.NetworkId = networkId;
            pkt.Cast = cast;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            pkt.ItemId = itemId;
            await sender.BroadcastAsync(targets, pkt, nameof(AnglerSeenEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(AnglerSeenEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchFishingChangedEventAsync(IConnection connection, FishingPhase phase, int tileX, int tileY, uint itemId, StreamSender sender)
    {
        try
        {
            using PacketScope<FishingChangedEvent> lease = PacketFactory<FishingChangedEvent>.Acquire();
            FishingChangedEvent pkt = lease.Value;
            pkt.Phase = phase;
            pkt.TileX = tileX;
            pkt.TileY = tileY;
            pkt.ItemId = (ushort)itemId;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(FishingChangedEvent), ex);
        }
    }
}
