// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Replication.Messages;

namespace Carbon.Application.World.Replication.Sending;

/// <summary>How the news of goods is sent: wallet, containers and trade.</summary>
internal static class GoodsSends
{
    public static void Wallet(in OutboundWalletSync m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Commerce.SendWalletChangedEvent(m.ConnectionId, m.Gold, m.Diamonds, m.Sequence);

    public static void Furnace(in OutboundFurnaceStatus m, OutboundBatch _, WorldSinks sinks)
    {
        FurnaceStatusSnapshot status = m.Status;
        sinks.Furnaces.SendFurnaceChangedEvent(m.ConnectionId, in status);
    }

    public static void Chest(in OutboundChestStatus m, OutboundBatch _, WorldSinks sinks)
    {
        ChestStatusSnapshot status = m.Status;
        sinks.Chests.SendChestChangedEvent(m.ConnectionId, in status);
    }

    public static void QuickStack(in OutboundQuickStack m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Chests.SendQuickStack(m.ConnectionId, m.Moved);

    public static void NearbyStorage(in OutboundNearbyStorage m, OutboundBatch _, WorldSinks sinks) =>
        sinks.Chests.SendNearbyStorageChangedEvent(m.ConnectionId, m.ItemIds, m.Totals);

    public static void TradeInvite(in OutboundPlayerTradeInvite m, OutboundBatch _, WorldSinks sinks)
    {
        PlayerTradeInviteSnapshot invite = m.Invite;
        sinks.Trades.SendPlayerTradeInvitedEvent(m.ConnectionId, in invite);
    }

    public static void Trade(in OutboundPlayerTradeStatus m, OutboundBatch _, WorldSinks sinks)
    {
        PlayerTradeStatusSnapshot status = m.Status;
        sinks.Trades.SendPlayerTradeChangedEvent(m.ConnectionId, in status);
    }

    public static void TraderStock(in OutboundTraderStock m, OutboundBatch batch, WorldSinks sinks)
    {
        TraderStockSnapshot stock = new(
            m.TraderNetworkId,
            m.Kind,
            m.Epoch,
            m.SecondsUntilRestock,
            batch.TraderItemIds.Slice(m.OfferOffset, m.OfferCount),
            batch.TraderUnitPrices.Slice(m.OfferOffset, m.OfferCount),
            batch.TraderStocked.Slice(m.OfferOffset, m.OfferCount),
            batch.TraderRemaining.Slice(m.OfferOffset, m.OfferCount),
            batch.TraderSellItemIds.Slice(m.SellOffset, m.SellCount),
            batch.TraderSellPrices.Slice(m.SellOffset, m.SellCount),
            m.CanRepair,
            m.Currency);
        sinks.Commerce.SendTraderStockChangedEvent(m.ConnectionId, in stock);
    }
}
