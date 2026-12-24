// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Items.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking;

// Nearby chests (ADR-123): the totals push and the quick stack reply.
internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendQuickStack(ulong connectionId, int moved)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchQuickStackAsync(conn, moved, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendNearbyStorage(ulong connectionId, ushort[] itemIds, int[] totals)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchNearbyStorageAsync(conn, itemIds, totals, _logger);
        }
    }

    private static async Task DispatchQuickStackAsync(IConnection connection, int moved, ILogger logger)
    {
        try
        {
            using PacketScope<QuickStackResult> lease = PacketFactory<QuickStackResult>.Acquire();
            QuickStackResult pkt = lease.Value;
            pkt.Moved = moved;
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(QuickStackResult), ex);
        }
    }

    private static async Task DispatchNearbyStorageAsync(IConnection connection, ushort[] itemIds, int[] totals, ILogger logger)
    {
        try
        {
            using PacketScope<NearbyStorage> lease = PacketFactory<NearbyStorage>.Acquire();
            NearbyStorage pkt = lease.Value;
            try
            {
                pkt.ItemIds = itemIds;
                pkt.Totals = totals;
                await SendStreamAsync(connection, pkt).ConfigureAwait(false);
            }
            finally
            {
                pkt.ItemIds = [];
                pkt.Totals = [];
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(NearbyStorage), ex);
        }
    }
}
