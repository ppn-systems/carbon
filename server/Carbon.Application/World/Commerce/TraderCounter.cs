// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using System;
using System.Collections.Generic;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Economy.Trading;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Commerce;

/// <summary>
/// Opening, selling and buying at a trader, on the tick (ADR-025). Successful requests stage the changed slots, the
/// wallet and a fresh trader stock into the outbound tick buffer. Call under the world lock.
/// </summary>
internal sealed class TraderCounter
{
    private readonly TraderReach _reach;
    private readonly TraderBook _book;
    private readonly TraderStockMessage _stock;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldClock _clock;
    private readonly TimeProvider _time;
    private readonly Action<PlayerState> _markDirty;
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _modified = new(8);

    public TraderCounter(
        TraderReach reach,
        TraderBook book,
        TraderStockMessage stock,
        OutboundTickBuffer outbound,
        IWorldClock clock,
        TimeProvider time,
        Action<PlayerState> markDirty)
    {
        _reach = reach ?? throw new ArgumentNullException(nameof(reach));
        _book = book ?? throw new ArgumentNullException(nameof(book));
        _stock = stock ?? throw new ArgumentNullException(nameof(stock));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _markDirty = markDirty ?? throw new ArgumentNullException(nameof(markDirty));
    }

    /// <summary>Opens a trader.</summary>
    public OpStatus Open(ulong connectionId, ulong traderNetworkId)
    {
        OpStatus status = _reach.TryResolve(connectionId, traderNetworkId, out TraderAtCounter counter);
        return status != OpStatus.Ok ? status : _stock.Queue(in counter);
    }

    /// <summary>
    /// Sells a whole basket at the economy's vendor sell prices, all or nothing (ADR-025 D18). A refusal for changed
    /// prices still pushes a fresh stock, so the window can show them for a re-confirm.
    /// </summary>
    public WorldMutationOutcome SellBatch(ulong connectionId, ulong traderNetworkId, ReadOnlySpan<TradeLine> lines, long expectedGold)
    {
        OpStatus status = _reach.TryResolve(connectionId, traderNetworkId, out TraderAtCounter counter);
        if (status != OpStatus.Ok)
        {
            return TradeRefusal.Of(status, TradeBatchError.None);
        }

        if (!counter.Economy.Traders!.TryGet(counter.Trader.ProfileId, out TraderProfile profile))
        {
            return TradeRefusal.Of(OpStatus.NotFound, TradeBatchError.None);
        }

        PlayerState state = counter.Player;
        InventoryContainer bag = state.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[bag.Slots.Length];
        bag.Slots.CopyTo(before);
        TradeBatchOutcome sold = counter.Economy.Vendor.TrySellBatch(
            state.Wallet, bag, lines, PlayerInventoryLayout.BagLimit, expectedGold, _clock.CurrentTick, profile);
        return this.Finish(sold, in counter, before);
    }

    /// <summary>Buys a whole cart, all or nothing (ADR-025 D18).</summary>
    public WorldMutationOutcome BuyBatch(ulong connectionId, ulong traderNetworkId, ReadOnlySpan<TradeLine> lines, long epoch, long expectedGold)
    {
        OpStatus status = _reach.TryResolve(connectionId, traderNetworkId, out TraderAtCounter counter);
        if (status != OpStatus.Ok)
        {
            return TradeRefusal.Of(status, TradeBatchError.None);
        }

        PlayerState state = counter.Player;
        InventoryContainer bag = state.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[bag.Slots.Length];
        bag.Slots.CopyTo(before);
        TradeBatchOutcome bought = _book.TryBuyBatch(
            counter.Economy.Traders!,
            counter.Economy.Prices,
            counter.Trader,
            _time.GetUtcNow().ToUnixTimeSeconds(),
            state.Wallet,
            bag,
            lines,
            epoch,
            expectedGold,
            _stock.PriceStage(in counter),
            Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity),
            _clock.CurrentTick);
        return this.Finish(bought, in counter, before);
    }

    private WorldMutationOutcome Finish(in TradeBatchOutcome outcome, in TraderAtCounter counter, ReadOnlySpan<ItemSlot> before)
    {
        if (!outcome.IsOk)
        {
            // Both mean the buyer's stock is out of date, so they get the stock as it is now.
            if (outcome.Error is TradeBatchError.PricesChanged or TradeBatchError.SoldOut)
            {
                _ = _stock.Queue(in counter);
            }

            return TradeRefusal.Of(TradeBatchOutcome.ToOpStatus(outcome.Error), outcome.Error, outcome.Line);
        }

        this.StageChanges(counter.Player, before);
        OpStatus stock = _stock.Queue(in counter);
        return new WorldMutationOutcome(stock, new TraderBatchReceipt(TradeBatchError.None, byte.MaxValue).Pack());
    }

    private void StageChanges(PlayerState state, ReadOnlySpan<ItemSlot> before)
    {
        _modified.Clear();
        InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _modified);
        for (int i = 0; i < _modified.Count; i++)
        {
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, _modified[i].SlotIndex, _modified[i].Slot));
        }

        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(state.Session.ConnectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
        _markDirty(state);
    }
}
