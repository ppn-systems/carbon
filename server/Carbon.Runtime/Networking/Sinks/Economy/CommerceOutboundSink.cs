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
using Carbon.Runtime.Networking.Rows;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Runtime.Networking.Sinks.Economy;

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

        TraderStockHeader header = new(
            TraderNetworkId: stock.TraderNetworkId,
            Kind: stock.Kind,
            Epoch: stock.Epoch,
            SecondsUntilRestock: stock.SecondsUntilRestock,
            CanRepair: stock.CanRepair,
            UsesDiamonds: stock.Currency == (byte)CurrencyKind.Diamond);
        _ = this.DispatchOpenTraderReplyAsync(conn, header, rows);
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

    private async Task DispatchOpenTraderReplyAsync(IConnection connection, TraderStockHeader header, TraderStockRows rows)
    {
        try
        {
            using PacketScope<OpenTraderReply> lease = PacketFactory<OpenTraderReply>.Acquire();
            PopulateOpenTraderReply(lease.Value, in header, rows);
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
            _sender.Report(nameof(OpenTraderReply), ex);
        }
        finally
        {
            if (!ReferenceEquals(rows, TraderStockRows.Empty))
            {
                _traderStockRows.Return(rows);
            }
        }
    }

    internal static void PopulateOpenTraderReply(OpenTraderReply pkt, in TraderStockHeader header, TraderStockRows rows)
    {
        pkt.TraderNetworkId = header.TraderNetworkId;
        pkt.Kind = header.Kind;
        pkt.Epoch = header.Epoch;
        pkt.SecondsUntilRestock = header.SecondsUntilRestock;
        pkt.Offers = rows.Offers;
        pkt.SellPrices = rows.SellPrices;
        pkt.CanRepair = header.CanRepair;
        pkt.UsesDiamonds = header.UsesDiamonds;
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
