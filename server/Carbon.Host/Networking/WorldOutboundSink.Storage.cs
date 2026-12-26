// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Items.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking;

// Nearby chests (ADR-123): the totals push and the quick stack reply.
internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendQuickStack(ulong connectionId, int moved)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchQuickStackAsync(conn, moved, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendNearbyStorage(ulong connectionId, ushort[] itemIds, int[] totals)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchNearbyStorageAsync(conn, itemIds, totals, _sender);
        }
    }

    private static async Task DispatchQuickStackAsync(IConnection connection, int moved, StreamSender sender)
    {
        try
        {
            using PacketScope<QuickStackResult> lease = PacketFactory<QuickStackResult>.Acquire();
            QuickStackResult pkt = lease.Value;
            pkt.Moved = moved;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(QuickStackResult), ex);
        }
    }

    private static async Task DispatchNearbyStorageAsync(IConnection connection, ushort[] itemIds, int[] totals, StreamSender sender)
    {
        try
        {
            using PacketScope<NearbyStorage> lease = PacketFactory<NearbyStorage>.Acquire();
            NearbyStorage pkt = lease.Value;
            try
            {
                pkt.ItemIds = itemIds;
                pkt.Totals = totals;
                await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
            }
            finally
            {
                pkt.ItemIds = [];
                pkt.Totals = [];
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(NearbyStorage), ex);
        }
    }
}
