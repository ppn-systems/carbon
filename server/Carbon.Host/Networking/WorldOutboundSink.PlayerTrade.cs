// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Items.S2C;
using Carbon.Items.Containers;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Host.Networking;

// Player-to-player trade (ADR-059): pooled invites and trade states. Trades are rare player actions (normal path), so
// the line columns are plain arrays sized to the offer.
internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendPlayerTradeInvite(ulong connectionId, in PlayerTradeInviteSnapshot invite)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPlayerTradeInviteAsync(conn, invite, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerTradeStatus(ulong connectionId, in PlayerTradeStatusSnapshot status)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchPlayerTradeStatusAsync(conn, status, _logger);
        }
    }

    private static async Task DispatchPlayerTradeInviteAsync(IConnection connection, PlayerTradeInviteSnapshot invite, ILogger logger)
    {
        try
        {
            using PacketScope<PlayerTradeInvite> lease = PacketFactory<PlayerTradeInvite>.Acquire();
            PlayerTradeInvite pkt = lease.Value;
            pkt.RequesterNetworkId = invite.RequesterNetworkId;
            pkt.RequesterName = invite.RequesterName;
            pkt.ExpiresInSeconds = invite.ExpiresInSeconds;
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(PlayerTradeInvite), ex);
        }
    }

    private static async Task DispatchPlayerTradeStatusAsync(IConnection connection, PlayerTradeStatusSnapshot status, ILogger logger)
    {
        try
        {
            using PacketScope<PlayerTradeStatus> lease = PacketFactory<PlayerTradeStatus>.Acquire();
            PlayerTradeStatus pkt = lease.Value;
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
            ushort[] itemIds = new ushort[n];
            ushort[] quantities = new ushort[n];
            float[] durabilities = new float[n];
            byte[] upgradeLevels = new byte[n];
            ulong[] enchantLines = new ulong[n];
            byte[] enchantCounts = new byte[n];
            ushort[] sockets = new ushort[n];
            for (int i = 0; i < n; i++)
            {
                ItemSlot item = lines[i].Item;
                bagSlots[i] = lines[i].BagSlot;
                itemIds[i] = (ushort)Math.Min(item.ItemId, ushort.MaxValue);
                quantities[i] = (ushort)Math.Clamp(item.Quantity, 0, ushort.MaxValue);
                durabilities[i] = item.Durability;
                upgradeLevels[i] = item.UpgradeLevel;
                enchantLines[i] = item.Enchantments.PackedLines;
                enchantCounts[i] = item.Enchantments.AppliedCount;
                sockets[i] = item.Sockets.Packed;
            }

            pkt.BagSlots = bagSlots;
            pkt.ItemIds = itemIds;
            pkt.Quantities = quantities;
            pkt.Durabilities = durabilities;
            pkt.UpgradeLevels = upgradeLevels;
            pkt.EnchantLines = enchantLines;
            pkt.EnchantCounts = enchantCounts;
            pkt.Sockets = sockets;
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(PlayerTradeStatus), ex);
        }
    }
}
