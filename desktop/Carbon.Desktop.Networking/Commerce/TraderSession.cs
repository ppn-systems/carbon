// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Traders;
using Carbon.Contracts.Items.Traders.C2S;
using Carbon.Contracts.Items.Traders.S2C;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Networking.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Commerce;

/// <summary>
/// Trading with village traders (ADR-025): the server answers with <see cref="OpenTraderReply"/>; the client keeps the last one as
/// <see cref="ActiveTrader"/> while the window is open and sends the committed basket or cart as one batch (ADR-025 D18),
/// queuing the answer for the window and showing a toast when one is refused.
/// </summary>
/// <param name="outbox">Where it sends from.</param>
/// <param name="notify">Queues a HUD toast (thread-safe).</param>
internal sealed class TraderSession(PacketOutbox outbox, Action<string> notify) : SessionFeature, ITraderSession
{
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly Action<string> _notify = notify ?? throw new ArgumentNullException(nameof(notify));
    private readonly ConcurrentQueue<TradeBatchReply> _replies = new();
    private TraderView? _activeTrader;
    private ulong _requestedTrader;

    /// <inheritdoc/>
    public TraderView? ActiveTrader => Volatile.Read(ref _activeTrader);

    /// <inheritdoc/>
    public bool TryOpen(ulong traderNetworkId)
    {
        if (traderNetworkId == 0UL || this.Connected() is not TcpSession session)
        {
            return false;
        }

        Volatile.Write(ref _requestedTrader, traderNetworkId);
        _ = PacketOutbox.SendAsync<OpenTrader>(session, p => p.TraderNetworkId = traderNetworkId);
        return true;
    }

    /// <inheritdoc/>
    public bool TrySellBatch(ulong traderNetworkId, ReadOnlySpan<TradeBasketLine> lines, long expectedGold)
    {
        if (!this.CanCommit(traderNetworkId, lines) || this.Connected() is not TcpSession session)
        {
            return false;
        }

        ushort[] slots = new ushort[lines.Length];
        ushort[] items = new ushort[lines.Length];
        ushort[] quantities = new ushort[lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            slots[i] = (ushort)lines[i].Slot;
            items[i] = (ushort)lines[i].ItemId;
            quantities[i] = (ushort)Math.Min(ushort.MaxValue, lines[i].Quantity);
        }

        _ = this.CommitAsync<SellItemsToTrader>(session, traderNetworkId, TradeBatchKind.Sell, p =>
        {
            p.TraderNetworkId = traderNetworkId;
            p.SlotIndices = slots;
            p.ItemIds = items;
            p.Quantities = quantities;
            p.ExpectedGold = expectedGold;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryBuyBatch(ulong traderNetworkId, long epoch, ReadOnlySpan<TradeBasketLine> lines, long expectedGold)
    {
        if (!this.CanCommit(traderNetworkId, lines) || this.Connected() is not TcpSession session)
        {
            return false;
        }

        byte[] slots = new byte[lines.Length];
        ushort[] items = new ushort[lines.Length];
        ushort[] quantities = new ushort[lines.Length];
        for (int i = 0; i < lines.Length; i++)
        {
            slots[i] = (byte)lines[i].Slot;
            items[i] = (ushort)lines[i].ItemId;
            quantities[i] = (ushort)Math.Min(ushort.MaxValue, lines[i].Quantity);
        }

        _ = this.CommitAsync<BuyItemsFromTrader>(session, traderNetworkId, TradeBatchKind.Buy, p =>
        {
            p.TraderNetworkId = traderNetworkId;
            p.Epoch = epoch;
            p.StockSlots = slots;
            p.ItemIds = items;
            p.Quantities = quantities;
            p.ExpectedGold = expectedGold;
        });
        return true;
    }

    /// <inheritdoc/>
    public bool TryTakeBatchReply(out TradeBatchReply reply) => _replies.TryDequeue(out reply);

    /// <inheritdoc/>
    public void Close()
    {
        Volatile.Write(ref _requestedTrader, 0UL);
        Volatile.Write(ref _activeTrader, null);
    }

    /// <summary>Forgets the shop and the answers not shown yet (the world session ended).</summary>
    public void Reset()
    {
        this.Close();
        _replies.Clear();
    }

    /// <summary>Handles an <see cref="OpenTraderReply"/> (network thread).</summary>
    public void OnStock(OpenTraderReply pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);

        // Only the trader the player asked for opens (a late push after closing the window is ignored).
        if (pkt.TraderNetworkId != Volatile.Read(ref _requestedTrader))
        {
            return;
        }

        ReadOnlySpan<TraderOfferWire> offers = pkt.Offers.Span;
        ushort[] itemIds = new ushort[offers.Length];
        int[] unitPrices = new int[offers.Length];
        ushort[] stocked = new ushort[offers.Length];
        ushort[] remaining = new ushort[offers.Length];
        for (int i = 0; i < offers.Length; i++)
        {
            (itemIds[i], unitPrices[i], stocked[i], remaining[i]) =
                (offers[i].ItemId, offers[i].UnitPrice, offers[i].Stocked, offers[i].Remaining);
        }

        ReadOnlySpan<TraderPriceWire> prices = pkt.SellPrices.Span;
        ushort[] sellItemIds = new ushort[prices.Length];
        int[] sellPrices = new int[prices.Length];
        for (int i = 0; i < prices.Length; i++)
        {
            (sellItemIds[i], sellPrices[i]) = (prices[i].ItemId, prices[i].UnitPrice);
        }

        TraderView view = new(
            pkt.TraderNetworkId,
            pkt.Kind,
            pkt.Epoch,
            DateTimeOffset.UtcNow.AddSeconds(pkt.SecondsUntilRestock),
            itemIds,
            unitPrices,
            stocked,
            remaining,
            sellItemIds,
            sellPrices,
            pkt.CanRepair,
            pkt.UsesDiamonds);
        Volatile.Write(ref _activeTrader, view);
    }

    // What is done with the answer to a batch sent now. The shop may be closed before the answer comes; its refusal still
    // names what it takes.
    internal Action<TradeBatchReply> Answering()
    {
        bool usesDiamonds = this.ActiveTrader?.UsesDiamonds ?? false;
        return answer =>
        {
            _replies.Enqueue(answer);
            if (!answer.IsOk)
            {
                _notify(answer.Status == OpStatus.RateLimited ? GameText.Get(RequestRejections.TooFastKey) : TradeRefusalTexts.Failure(answer, usesDiamonds));
            }
        };
    }

    private TcpSession? Connected() => _outbox.Ready is { IsConnected: true } session ? session : null;

    private bool CanCommit(ulong traderNetworkId, ReadOnlySpan<TradeBasketLine> lines) =>
        traderNetworkId != 0UL && !lines.IsEmpty && lines.Length <= SaleBasket.MaxLines && this.ActiveTrader?.TraderNetworkId == traderNetworkId;

    // Sends a basket or cart and queues the server's answer for the window; a lost request answers as a plain failure,
    // so the window never waits forever.
    private async Task CommitAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(TcpSession session, ulong traderNetworkId, TradeBatchKind kind, Action<TPacket> populate)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        TradeBatchReply answer;
        Action<TradeBatchReply> conclude = this.Answering();
        try
        {
            RequestOptions options = RequestOptions.Default.WithTimeout(4000).WithEncrypt(session.State.EncryptionEnabled).WithFailOnDirective(true);
            using PacketScope<TPacket> lease = PacketFactory<TPacket>.Acquire();
            populate(lease.Value);
            using TradeWithTraderReply reply = await session.RequestAsync<TradeWithTraderReply>(lease.Value, options, predicate: null, CancellationToken.None).ConfigureAwait(false);
            answer = new TradeBatchReply(reply.TraderNetworkId, reply.Kind, reply.Status, reply.Error, reply.Line);
        }
        catch (RequestRejectedException ex)
        {
            answer = new TradeBatchReply(traderNetworkId, kind, RequestRejections.StatusOf(ex, OpStatus.Invalid), TradeBatchError.None, TradeWithTraderReply.NoLine);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            answer = new TradeBatchReply(traderNetworkId, kind, OpStatus.Invalid, TradeBatchError.None, TradeWithTraderReply.NoLine);
        }

        conclude(answer);
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) => subscriptions.Add(tcp.On<OpenTraderReply>(this.OnStock));
}
