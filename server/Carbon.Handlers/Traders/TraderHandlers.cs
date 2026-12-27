// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Traders;
using Carbon.Contracts.Items.Traders.C2S;
using Carbon.Contracts.Items.Traders.S2C;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Traders;

/// <summary>Trading with village traders (ADR-025).</summary>
/// <remarks>
/// Requests are queued on the world tick (ADR-017); the stock itself is pushed
/// with TraderStockChangedEvent when a request succeeds.
/// </remarks>
[PacketHandler("Carbon.Traders")]
public sealed class TraderHandlers
{
    private const int MaxSellBatchLines = 36;
    private const int MaxBuyBatchLines = 16;

    private readonly IConnectionPort<IWorldTradeService> _traders;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="TraderHandlers"/> class.</summary>
    public TraderHandlers(IConnectionPort<IWorldTradeService> traders, ISessionTransportRegistry transports)
    {
        _traders = traders ?? throw new ArgumentNullException(nameof(traders));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x50C0</c>. Opens a trader; replies with <c>MutationResultEvent</c> only on failure.</summary>
    [PacketOpcode(ItemOpCode.OpenTrader)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandleTraderOpenAsync(IPacketContext<OpenTrader> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while suspended (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        ulong trader = context.Packet.TraderNetworkId;
        WorldMutationOutcome outcome = await _traders.Resolve(connectionId).SubmitTraderOpenAsync(connectionId, trader).ConfigureAwait(false);
        if (outcome.Status != OpStatus.Ok)
        {
            await PacketReplies.SendMutationAsync(sender, outcome.Status, ItemOpCode.OpenTrader, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Opcode <c>0x50C2</c>. Sells a whole basket, all or nothing; replies with <see cref="TradeBatchResultEvent"/> (ADR-025 D18).</summary>
    [PacketOpcode(ItemOpCode.SellItemsToTrader)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleTraderSellBatchAsync(IPacketContext<SellItemsToTrader> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Copied before the first await: the pooled packet and its lists may be recycled while suspended.
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        IConnection connection = context.Connection;
        SellItemsToTrader p = context.Packet;
        ulong trader = p.TraderNetworkId;
        if (p.SlotIndices is not { Length: > 0 and <= MaxSellBatchLines } slotIndices ||
            p.ItemIds is not { Length: int itemLen } itemIds ||
            p.Quantities is not { Length: int qtyLen } quantities ||
            itemLen != slotIndices.Length ||
            qtyLen != slotIndices.Length)
        {
            await ReplyBatchAsync(
                sender,
                trader,
                TradeBatchKind.Sell,
                new WorldMutationOutcome(OpStatus.Invalid, new TraderBatchReceipt(TradeBatchError.InvalidRequest, byte.MaxValue).Pack()),
                ct).ConfigureAwait(false);
            return;
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        WorldMutationOutcome outcome = await _traders.Resolve(connectionId).SubmitTraderSellBatchAsync(
            connectionId,
            trader,
            [.. slotIndices],
            [.. itemIds],
            [.. quantities],
            p.ExpectedGold).ConfigureAwait(false);
        await ReplyBatchAsync(sender, trader, TradeBatchKind.Sell, outcome, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x50C4</c>. Buys a whole cart, all or nothing; replies with <see cref="TradeBatchResultEvent"/> (ADR-025 D18).</summary>
    [PacketOpcode(ItemOpCode.BuyItemsFromTrader)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleTraderBuyBatchAsync(IPacketContext<BuyItemsFromTrader> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        IConnection connection = context.Connection;
        BuyItemsFromTrader p = context.Packet;
        ulong trader = p.TraderNetworkId;
        if (p.StockSlots is not { Length: > 0 and <= MaxBuyBatchLines } stockSlots ||
            p.ItemIds is not { Length: int itemLen } itemIds ||
            p.Quantities is not { Length: int qtyLen } quantities ||
            itemLen != stockSlots.Length ||
            qtyLen != stockSlots.Length)
        {
            await ReplyBatchAsync(
                sender,
                trader,
                TradeBatchKind.Buy,
                new WorldMutationOutcome(OpStatus.Invalid, new TraderBatchReceipt(TradeBatchError.InvalidRequest, byte.MaxValue).Pack()),
                ct).ConfigureAwait(false);
            return;
        }

        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);
        WorldMutationOutcome outcome = await _traders.Resolve(connectionId).SubmitTraderBuyBatchAsync(
            connectionId,
            trader,
            p.Epoch,
            [.. stockSlots],
            [.. itemIds],
            [.. quantities],
            p.ExpectedGold).ConfigureAwait(false);
        await ReplyBatchAsync(sender, trader, TradeBatchKind.Buy, outcome, ct).ConfigureAwait(false);
    }

    private static async Task ReplyBatchAsync(IPacketSender sender, ulong trader, TradeBatchKind kind, WorldMutationOutcome outcome, CancellationToken ct)
    {
        TraderBatchReceipt receipt = TraderBatchReceipt.Unpack(outcome.Revision);
        using PacketScope<TradeBatchResultEvent> lease = PacketFactory<TradeBatchResultEvent>.Acquire();
        TradeBatchResultEvent reply = lease.Value;
        reply.TraderNetworkId = trader;
        reply.Kind = kind;
        reply.Status = outcome.Status;
        reply.Error = outcome.Status == OpStatus.Ok ? TradeBatchError.None : receipt.Error;
        reply.Line = outcome.Status == OpStatus.Ok ? TradeBatchResultEvent.NoLine : receipt.Line;
        await sender.ReplyAsync(reply, ct).ConfigureAwait(false);
    }
}
