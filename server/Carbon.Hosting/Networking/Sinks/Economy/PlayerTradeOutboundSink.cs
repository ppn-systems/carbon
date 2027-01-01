// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Commerce.Trading;
using Carbon.Abstractions.World.Sinks.Economy;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Exchange.S2C;
using Carbon.Hosting.Networking.Rows;
using Carbon.Items.Containers;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Hosting.Networking.Sinks.Economy;

/// <summary>Trades between players (ADR-059): pooled invites and trade states.</summary>
internal sealed class PlayerTradeOutboundSink : IPlayerTradeOutboundSink
{
    private readonly StreamSender _sender;

    public PlayerTradeOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendPlayerTradeInvitedEvent(ulong connectionId, in PlayerTradeInviteSnapshot invite)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPlayerTradeInvitedEventAsync(conn, invite, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerTradeChangedEvent(ulong connectionId, in PlayerTradeStatusSnapshot status)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPlayerTradeChangedEventAsync(conn, status, _sender);
        }
    }

    private static async Task DispatchPlayerTradeInvitedEventAsync(IConnection connection, PlayerTradeInviteSnapshot invite, StreamSender sender)
    {
        try
        {
            using PacketScope<PlayerTradeInvitedEvent> lease = PacketFactory<PlayerTradeInvitedEvent>.Acquire();
            PlayerTradeInvitedEvent pkt = lease.Value;
            pkt.RequesterNetworkId = invite.RequesterNetworkId;
            pkt.RequesterName = invite.RequesterName;
            pkt.ExpiresInSeconds = invite.ExpiresInSeconds;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PlayerTradeInvitedEvent), ex);
        }
    }

    private static TradeLineWire[] ToLineWires(ReadOnlySpan<PlayerTradeLine> lines)
    {
        TradeLineWire[] rows = lines.IsEmpty ? [] : new TradeLineWire[lines.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            ItemSlot item = lines[i].Item;
            rows[i] = new TradeLineWire { BagSlot = lines[i].BagSlot, Stack = item.ToStackWire() };
        }

        return rows;
    }

    private static async Task DispatchPlayerTradeChangedEventAsync(IConnection connection, PlayerTradeStatusSnapshot status, StreamSender sender)
    {
        try
        {
            using PacketScope<PlayerTradeChangedEvent> lease = PacketFactory<PlayerTradeChangedEvent>.Acquire();
            PlayerTradeChangedEvent pkt = lease.Value;
            pkt.SessionId = status.SessionId;
            pkt.Phase = status.Phase;
            pkt.Result = status.Result;
            pkt.PartnerNetworkId = status.PartnerNetworkId;
            pkt.PartnerName = status.PartnerName;
            pkt.Revision = status.Revision;
            pkt.ConfirmCountdownMs = status.ConfirmCountdownMs;
            pkt.Consent = status.Consent;
            pkt.MyGold = status.MyGold;
            pkt.TheirGold = status.TheirGold;

            ReadOnlySpan<PlayerTradeLine> lines = status.Lines;
            int mine = Math.Min(status.MyLineCount, lines.Length);
            pkt.MyLines = ToLineWires(lines[..mine]);
            pkt.TheirLines = ToLineWires(lines[mine..]);
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PlayerTradeChangedEvent), ex);
        }
    }
}
