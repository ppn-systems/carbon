// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks.Combat;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Contracts.Adventures.WorldBosses.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Hosting.Networking.Sinks.Combat;

/// <summary>The world boss (ADR-102): one status a second while a turn shows.</summary>
internal sealed class WorldBossOutboundSink : IWorldBossOutboundSink
{
    private readonly StreamSender _sender;

    public WorldBossOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendWorldBossChangedEvent(ulong connectionId, in WorldBossStatusSnapshot status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchWorldBossChangedEventAsync(conn, status, _sender);
        }
    }

    private static async Task DispatchWorldBossChangedEventAsync(IConnection connection, WorldBossStatusSnapshot status, StreamSender sender)
    {
        try
        {
            using PacketScope<WorldBossChangedEvent> lease = PacketFactory<WorldBossChangedEvent>.Acquire();
            WorldBossChangedEvent pkt = lease.Value;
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
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(WorldBossChangedEvent), ex);
        }
    }
}
