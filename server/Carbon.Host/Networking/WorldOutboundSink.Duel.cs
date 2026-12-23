// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Entities.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking;

// Duels (ADR-084): a status per change and one a second while a duel runs.
internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendDuelStatus(ulong connectionId, in DuelStatusSnapshot status)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchDuelStatusAsync(conn, status, _logger);
        }
    }

    private static async Task DispatchDuelStatusAsync(IConnection connection, DuelStatusSnapshot status, ILogger logger)
    {
        try
        {
            using PacketScope<DuelStatus> lease = PacketFactory<DuelStatus>.Acquire();
            DuelStatus pkt = lease.Value;
            pkt.Phase = status.Phase;
            pkt.Result = status.Result;
            pkt.Incoming = status.Incoming;
            pkt.OpponentNetworkId = status.OpponentNetworkId;
            pkt.CenterX = status.CenterX;
            pkt.CenterY = status.CenterY;
            pkt.Radius = status.Radius;
            pkt.TimeLeftMs = status.TimeLeftMs;
            pkt.ReturnMs = status.ReturnMs;
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(DuelStatus), ex);
        }
    }
}
