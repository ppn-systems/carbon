// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks.Economy;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.S2C;
using Carbon.Contracts.Items.Traders;
using Carbon.Contracts.Items.Traders.S2C;
using Carbon.Economy.Currency;
using Carbon.Host.Networking.Rows;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Host.Networking.Sinks.Economy;

/// <summary>Wallets, traders and forge news.</summary>
internal sealed class CommerceOutboundSink : ICommerceOutboundSink
{
    private readonly StreamSender _sender;
    private readonly TypedObjectPool<TraderStockRows> _traderStockRows;

    public CommerceOutboundSink(StreamSender sender)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _traderStockRows = ObjectPool.Default.CreateTypedPool<TraderStockRows>();
    }

    /// <inheritdoc/>
    public void SendWalletChangedEvent(ulong connectionId, long gold, long diamonds, ulong sequence)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchWalletChangedEventAsync(conn, gold, diamonds, sequence, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendOpenTraderReply(ulong connectionId, in TraderStockSnapshot stock)
    {
        if (!_sender.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        TraderStockRows rows;
        if (stock.ItemIds.IsEmpty && stock.SellItemIds.IsEmpty)
        {
            rows = TraderStockRows.Empty;
        }
        else
        {
            rows = _traderStockRows.Get();
            rows.CopyFrom(in stock);
        }

        _ = DispatchOpenTraderReplyAsync(
            conn,
            stock.TraderNetworkId,
            stock.Kind,
            stock.Epoch,
            stock.SecondsUntilRestock,
            stock.CanRepair,
            stock.Currency == (byte)CurrencyKind.Diamond,
            rows,
            _traderStockRows,
            _sender);
    }

    /// <inheritdoc/>
    public void SendEnhancementAnnouncedEvent(
        ReadOnlySpan<ulong> recipientConnectionIds,
        string playerName,
        ushort itemId,
        EnhancementOutcome outcome,
        byte level)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchEnhancementAnnouncedEventAsync(targets!, playerName, itemId, outcome, level, _sender);
        }
    }

    private static async Task DispatchWalletChangedEventAsync(IConnection connection, long gold, long diamonds, ulong sequence, StreamSender sender)
    {
        try
        {
            using PacketScope<WalletChangedEvent> lease = PacketFactory<WalletChangedEvent>.Acquire();
            WalletChangedEvent pkt = lease.Value;
            pkt.Gold = gold;
            pkt.Diamonds = diamonds;
            pkt.Sequence = sequence;

            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(WalletChangedEvent), ex);
        }
    }

    private static async Task DispatchOpenTraderReplyAsync(
        IConnection connection,
        ulong traderNetworkId,
        TraderKind kind,
        long epoch,
        int secondsUntilRestock,
        bool canRepair,
        bool usesDiamonds,
        TraderStockRows rows,
        TypedObjectPool<TraderStockRows> pool,
        StreamSender sender)
    {
        try
        {
            using PacketScope<OpenTraderReply> lease = PacketFactory<OpenTraderReply>.Acquire();
            PopulateOpenTraderReply(lease.Value, traderNetworkId, kind, epoch, secondsUntilRestock, canRepair, usesDiamonds, rows);
            try
            {
                await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
            }
            finally
            {
                ClearTraderStockRows(lease.Value);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(OpenTraderReply), ex);
        }
        finally
        {
            if (!ReferenceEquals(rows, TraderStockRows.Empty))
            {
                pool.Return(rows);
            }
        }
    }

    internal static void PopulateOpenTraderReply(
        OpenTraderReply pkt,
        ulong traderNetworkId,
        TraderKind kind,
        long epoch,
        int secondsUntilRestock,
        bool canRepair,
        bool usesDiamonds,
        TraderStockRows rows)
    {
        pkt.TraderNetworkId = traderNetworkId;
        pkt.Kind = kind;
        pkt.Epoch = epoch;
        pkt.SecondsUntilRestock = secondsUntilRestock;
        pkt.Offers = rows.Offers;
        pkt.SellPrices = rows.SellPrices;
        pkt.CanRepair = canRepair;
        pkt.UsesDiamonds = usesDiamonds;
    }

    internal static void ClearTraderStockRows(OpenTraderReply pkt)
    {
        pkt.Offers = ReadOnlyMemory<TraderOfferWire>.Empty;
        pkt.SellPrices = ReadOnlyMemory<TraderPriceWire>.Empty;
    }

    private static async Task DispatchEnhancementAnnouncedEventAsync(
        List<IConnection> targets,
        string playerName,
        ushort itemId,
        EnhancementOutcome outcome,
        byte level,
        StreamSender sender)
    {
        try
        {
            using PacketScope<EnhancementAnnouncedEvent> lease = PacketFactory<EnhancementAnnouncedEvent>.Acquire();
            EnhancementAnnouncedEvent pkt = lease.Value;
            pkt.PlayerName = playerName ?? string.Empty;
            pkt.ItemId = itemId;
            pkt.Outcome = outcome;
            pkt.Level = level;
            await sender.BroadcastAsync(targets, pkt, nameof(EnhancementAnnouncedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(EnhancementAnnouncedEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }
}
