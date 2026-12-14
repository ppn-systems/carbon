// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.S2C;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Host.Networking.Columns;

namespace Carbon.Host.Networking;

internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendWalletSync(ulong connectionId, long gold, long diamonds, ulong sequence)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchWalletSyncAsync(conn, gold, diamonds, sequence, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendTraderStock(ulong connectionId, in TraderStockSnapshot stock)
    {
        if (!this.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        TraderStockColumns columns;
        if (stock.ItemIds.IsEmpty && stock.SellItemIds.IsEmpty)
        {
            columns = TraderStockColumns.Empty;
        }
        else
        {
            columns = _traderStockColumns.Get();
            columns.CopyFrom(in stock);
        }

        _ = DispatchTraderStockAsync(
            conn,
            stock.TraderNetworkId,
            stock.Kind,
            stock.Epoch,
            stock.SecondsUntilRestock,
            stock.CanRepair,
            stock.Currency,
            columns,
            _traderStockColumns,
            _logger);
    }

    /// <inheritdoc/>
    public void SendEnhancementAnnouncement(
        ReadOnlySpan<ulong> recipientConnectionIds,
        string playerName,
        ushort itemId,
        EnhancementOutcome outcome,
        byte level)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchEnhancementAnnouncementAsync(targets!, playerName, itemId, outcome, level, _logger);
        }
    }

    private static async Task DispatchWalletSyncAsync(IConnection connection, long gold, long diamonds, ulong sequence, ILogger logger)
    {
        try
        {
            using PacketScope<WalletSync> lease = PacketFactory<WalletSync>.Acquire();
            WalletSync pkt = lease.Value;
            pkt.Gold = gold;
            pkt.Diamonds = diamonds;
            pkt.Sequence = sequence;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(WalletSync), ex);
        }
    }

    private static async Task DispatchTraderStockAsync(
        IConnection connection,
        ulong traderNetworkId,
        TraderKind kind,
        long epoch,
        int secondsUntilRestock,
        bool canRepair,
        byte currency,
        TraderStockColumns columns,
        TypedObjectPool<TraderStockColumns> pool,
        ILogger logger)
    {
        try
        {
            using PacketScope<TraderStock> lease = PacketFactory<TraderStock>.Acquire();
            PopulateTraderStock(lease.Value, traderNetworkId, kind, epoch, secondsUntilRestock, canRepair, currency, columns);
            try
            {
                await SendStreamAsync(connection, lease.Value).ConfigureAwait(false);
            }
            finally
            {
                ClearTraderStockColumns(lease.Value);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(TraderStock), ex);
        }
        finally
        {
            if (!ReferenceEquals(columns, TraderStockColumns.Empty))
            {
                pool.Return(columns);
            }
        }
    }

    internal static void PopulateTraderStock(
        TraderStock pkt,
        ulong traderNetworkId,
        TraderKind kind,
        long epoch,
        int secondsUntilRestock,
        bool canRepair,
        byte currency,
        TraderStockColumns columns)
    {
        pkt.TraderNetworkId = traderNetworkId;
        pkt.Kind = kind;
        pkt.Epoch = epoch;
        pkt.SecondsUntilRestock = secondsUntilRestock;
        pkt.ItemIds = columns.ItemIds;
        pkt.UnitPrices = columns.UnitPrices;
        pkt.Stocked = columns.Stocked;
        pkt.Remaining = columns.Remaining;
        pkt.SellItemIds = columns.SellItemIds;
        pkt.SellPrices = columns.SellPrices;
        pkt.CanRepair = canRepair;
        pkt.Currency = currency;
    }

    internal static void ClearTraderStockColumns(TraderStock pkt)
    {
        pkt.ItemIds = ReadOnlyMemory<ushort>.Empty;
        pkt.UnitPrices = ReadOnlyMemory<int>.Empty;
        pkt.Stocked = ReadOnlyMemory<ushort>.Empty;
        pkt.Remaining = ReadOnlyMemory<ushort>.Empty;
        pkt.SellItemIds = ReadOnlyMemory<ushort>.Empty;
        pkt.SellPrices = ReadOnlyMemory<int>.Empty;
    }

    private static async Task DispatchEnhancementAnnouncementAsync(
        List<IConnection> targets,
        string playerName,
        ushort itemId,
        EnhancementOutcome outcome,
        byte level,
        ILogger logger)
    {
        try
        {
            using PacketScope<EnhancementAnnouncement> lease = PacketFactory<EnhancementAnnouncement>.Acquire();
            EnhancementAnnouncement pkt = lease.Value;
            pkt.PlayerName = playerName ?? string.Empty;
            pkt.ItemId = itemId;
            pkt.Outcome = outcome;
            pkt.Level = level;
            await BroadcastToTargetsAsync(targets, pkt, nameof(EnhancementAnnouncement), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(EnhancementAnnouncement), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }
}
