// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks.Environment;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Maps.Environment.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Runtime.Networking.Sinks.Environment;

/// <summary>The seasonal event that runs (ADR-109).</summary>
internal sealed class SeasonOutboundSink : ISeasonOutboundSink
{
    private readonly StreamSender _sender;

    public SeasonOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendSeasonChangedEvent(ulong connectionId, SeasonKind season, long endsAtUnixSeconds)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchSeasonChangedEventAsync(conn, season, endsAtUnixSeconds, _sender);
        }
    }

    private static async Task DispatchSeasonChangedEventAsync(IConnection connection, SeasonKind season, long endsAtUnixSeconds, StreamSender sender)
    {
        try
        {
            using PacketScope<SeasonChangedEvent> lease = PacketFactory<SeasonChangedEvent>.Acquire();
            SeasonChangedEvent pkt = lease.Value;
            pkt.Season = season;
            pkt.EndsAtUnixMs = endsAtUnixSeconds * 1000L;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(SeasonChangedEvent), ex);
        }
    }
}
