// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Sinks;
using Carbon.Contracts.Items.Exchange.S2C;
using Carbon.Host.Networking.Columns;
using Carbon.Items.Containers;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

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
            pkt.TradeFlags = status.Flags;
            pkt.MyGold = status.MyGold;
            pkt.TheirGold = status.TheirGold;
            pkt.MyLineCount = (byte)status.MyLineCount;

            PlayerTradeLine[] lines = status.Lines ?? [];
            int n = lines.Length;
            ushort[] bagSlots = new ushort[n];
            ushort[] quantities = new ushort[n];
            // The offer counts in ushort, so it writes its own quantities.
            ItemColumns columns = ItemColumns.Create(n, quantities: false);
            for (int i = 0; i < n; i++)
            {
                ItemSlot item = lines[i].Item;
                bagSlots[i] = lines[i].BagSlot;
                quantities[i] = (ushort)Math.Clamp(item.Quantity, 0, ushort.MaxValue);
                columns.Set(i, in item);
            }

            pkt.BagSlots = bagSlots;
            pkt.ItemIds = columns.ItemIds;
            pkt.Quantities = quantities;
            pkt.Durabilities = columns.Durabilities;
            pkt.UpgradeLevels = columns.UpgradeLevels;
            (pkt.EnchantLines, pkt.EnchantCounts, pkt.Sockets) = (columns.EnchantLines, columns.EnchantCounts, columns.Sockets);
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PlayerTradeChangedEvent), ex);
        }
    }
}
