// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Maps.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking;

// World boss (ADR-102): one status a second to each Overworld player while a turn shows.
internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendWorldBossStatus(ulong connectionId, in WorldBossStatusSnapshot status)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchWorldBossStatusAsync(conn, status, _logger);
        }
    }

    private static async Task DispatchWorldBossStatusAsync(IConnection connection, WorldBossStatusSnapshot status, ILogger logger)
    {
        try
        {
            using PacketScope<WorldBossStatus> lease = PacketFactory<WorldBossStatus>.Acquire();
            WorldBossStatus pkt = lease.Value;
            pkt.Phase = status.Phase;
            pkt.Species = status.Species;
            pkt.X = status.X;
            pkt.Y = status.Y;
            pkt.TimeLeftMs = status.TimeLeftMs;
            pkt.HealthPermille = status.HealthPermille;
            pkt.DamagePermille = status.DamagePermille;
            pkt.Hits = status.Hits;
            pkt.NearSeconds = status.NearSeconds;
            pkt.Qualified = status.Qualified;
            pkt.Gold = status.Gold;
            pkt.Items = status.Items;
            pkt.NoBuildTiles = status.NoBuildTiles;
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(WorldBossStatus), ex);
        }
    }
}
