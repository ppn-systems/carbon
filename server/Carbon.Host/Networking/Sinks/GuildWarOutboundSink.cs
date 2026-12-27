// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Social.GuildWars.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Guild wars (ADR-097): a status per change and one a second while a war runs.</summary>
internal sealed class GuildWarOutboundSink : IGuildWarOutboundSink
{
    private readonly StreamSender _sender;

    public GuildWarOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendGuildWarChangedEvent(ulong connectionId, in GuildWarStatusSnapshot status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchGuildWarChangedEventAsync(conn, status, _sender);
        }
    }

    private static async Task DispatchGuildWarChangedEventAsync(IConnection connection, GuildWarStatusSnapshot status, StreamSender sender)
    {
        try
        {
            using PacketScope<GuildWarChangedEvent> lease = PacketFactory<GuildWarChangedEvent>.Acquire();
            GuildWarChangedEvent pkt = lease.Value;
            pkt.Phase = status.Phase;
            pkt.Result = status.Result;
            pkt.OpponentName = status.OpponentName;
            pkt.OpponentTag = status.OpponentTag;
            pkt.Incoming = status.Incoming;
            pkt.SignedUp = status.SignedUp;
            pkt.Arena = status.Arena;
            pkt.Side = status.Side;
            pkt.OwnCount = status.OwnCount;
            pkt.EnemyCount = status.EnemyCount;
            pkt.OwnScore = status.OwnScore;
            pkt.EnemyScore = status.EnemyScore;
            pkt.CentreFlag = status.CentreFlag;
            pkt.NorthFlag = status.NorthFlag;
            pkt.SouthFlag = status.SouthFlag;
            pkt.TimeLeftMs = status.TimeLeftMs;
            pkt.RespawnMs = status.RespawnMs;
            pkt.Renown = status.Renown;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(GuildWarChangedEvent), ex);
        }
    }
}
