// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Economy.Trading;

namespace Carbon.Desktop.Abstractions.World.Economy.Trading;

/// <summary>
/// The buy side of the merchant's window: units of the trader's stock, at most what is left, and a total the purse must
/// cover. Nothing reaches the server until <see cref="Press"/>. Main thread only.
/// </summary>
public sealed class PurchaseCart
{
    private readonly StagedLines<long> _staged = new(TraderCatalog.MaxSlots);
    private readonly PricedStock _priced;

    internal PurchaseCart(PricedStock priced) => _priced = priced;

    /// <summary>Gets the lines.</summary>
    public IReadOnlyList<TradeBasketLine> Lines => _staged.Lines;

    /// <summary>Gets the gold the lines would cost.</summary>
    public long Total => _staged.Total;

    /// <summary>Gets whether a committed cart is waiting for the server's answer.</summary>
    public bool IsPending => _staged.IsPending;

    /// <summary>Gets whether prices or stock moved since the player last confirmed (the next Buy re-confirms).</summary>
    public bool PricesChanged => _staged.PricesChanged;

    /// <summary>Gets the units of stock slot <paramref name="stockSlot"/> in the cart.</summary>
    public int InCartAt(int stockSlot) => _staged.QuantityAt(stockSlot);

    /// <summary>Adds units of a stock slot, up to the units the trader has left.</summary>
    public bool AddFromStock(int stockSlot, TraderView trader, int units)
    {
        ArgumentNullException.ThrowIfNull(trader);
        if (this.IsPending || units <= 0 || (uint)stockSlot >= (uint)trader.Offers.Length)
        {
            return false;
        }

        int index = _staged.IndexOf(stockSlot);
        int staged = _staged.QuantityAt(stockSlot);
        int free = trader.Offers[stockSlot].Remaining - staged;
        if (free <= 0 || (index < 0 && _staged.IsFull))
        {
            return false;
        }

        _priced.Remember(trader);
        _staged.Put(index, new TradeBasketLine(stockSlot, trader.Offers[stockSlot].ItemId, staged + Math.Min(units, free), trader.Offers[stockSlot].UnitPrice));
        return true;
    }

    /// <summary>
    /// Changes what is in the cart of stock slot <paramref name="stockSlot"/> by <paramref name="delta"/> units, within
    /// <c>0..</c> the units left (0 removes its line).
    /// </summary>
    public bool Adjust(int stockSlot, int delta, TraderView trader)
    {
        ArgumentNullException.ThrowIfNull(trader);
        int lineIndex = _staged.IndexOf(stockSlot);
        if (this.IsPending || lineIndex < 0)
        {
            return false;
        }

        TradeBasketLine line = _staged[lineIndex];
        int left = (uint)line.Slot < (uint)trader.Offers.Length ? trader.Offers[line.Slot].Remaining : 0;
        int quantity = Math.Min(line.Quantity + delta, left);
        if (quantity <= 0)
        {
            _staged.RemoveAt(lineIndex);
        }
        else
        {
            _staged.Put(lineIndex, line with { Quantity = quantity });
        }

        return true;
    }

    /// <summary>Empties the cart (the cart's Clear).</summary>
    public void Clear()
    {
        if (!this.IsPending)
        {
            this.Reset();
        }
    }

    /// <summary>Commits the cart: re-confirms changed prices first, refuses a total above <paramref name="gold"/>, then sends it.</summary>
    public TradeBasketStep Press(ITraderSession session, TraderView trader, long gold, double now)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(trader);
        if (_staged.Held(this.Total, now) is { } held)
        {
            return held;
        }

        return this.Total > gold
            ? TradeBasketStep.NotEnoughGold
            : _staged.Committed(session.TryBuyBatch(trader.TraderNetworkId, trader.Epoch, _staged.Span, this.Total));
    }

    internal void Apply(in TradeBatchReply reply) => _ = _staged.Answer(in reply);

    internal void Reprice(TraderView trader, bool restocked)
    {
        for (int i = _staged.Count - 1; i >= 0; i--)
        {
            TradeBasketLine line = _staged[i];
            if ((uint)line.Slot >= (uint)trader.Offers.Length || trader.Offers[line.Slot].ItemId != line.ItemId)
            {
                _staged.MarkPricesChanged();
                _staged.RemoveAt(i);
                continue;
            }

            int price = trader.Offers[line.Slot].UnitPrice;
            int quantity = Math.Min(line.Quantity, trader.Offers[line.Slot].Remaining);
            if (restocked || price != line.UnitPrice || quantity != line.Quantity)
            {
                _staged.MarkPricesChanged();
            }

            if (quantity <= 0)
            {
                _staged.RemoveAt(i);
            }
            else
            {
                _staged.Put(i, line with { UnitPrice = price, Quantity = quantity });
            }
        }
    }

    internal void Reset() => _staged.Reset();
}
