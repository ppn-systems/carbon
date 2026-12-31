// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Traders;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Abstractions.World.Economy.Trading;

/// <summary>
/// The merchant window's staged trades (ADR-025 D18): the sale and the cart, and the stock they were priced by. Each side
/// goes to the server as one all-or-nothing batch. Prices come from the server's last <see cref="TraderView"/>; when a
/// later one changes what a staged line costs, the next press of that side re-confirms instead of sending (D21). Main
/// thread only.
/// </summary>
public sealed class TradeBasket
{
    private readonly PricedStock _priced = new();

    /// <summary>Initializes an empty basket.</summary>
    /// <param name="isFavorite">Gets whether an item id is a favourite: left out of bulk adds, and asked about before a sale.</param>
    public TradeBasket(Func<uint, bool>? isFavorite = null)
    {
        this.Sale = new SaleBasket(_priced, isFavorite);
        this.Cart = new PurchaseCart(_priced);
    }

    /// <summary>Gets the sell side.</summary>
    public SaleBasket Sale { get; }

    /// <summary>Gets the buy side.</summary>
    public PurchaseCart Cart { get; }

    /// <summary>Gets whether nothing is staged.</summary>
    internal bool IsEmpty => this.Sale.Lines.Count == 0 && this.Cart.Lines.Count == 0;

    /// <summary>Returns every staged line (closing the window, walking away). The server never saw them.</summary>
    public void Clear()
    {
        this.Sale.Reset();
        this.Cart.Reset();
        _priced.Forget();
    }

    /// <summary>
    /// Re-prices the staged lines against the server's latest stock and drops what the bag no longer holds. Call once a
    /// frame. A new stock that changes a staged price, the restock epoch, or a cart line's item flags a re-confirm.
    /// </summary>
    public void Sync(TraderView trader, ReadOnlySpan<ItemSlot> bag)
    {
        ArgumentNullException.ThrowIfNull(trader);
        if (_priced.Follow(trader, out bool restocked))
        {
            this.Sale.Reprice(trader);
            this.Cart.Reprice(trader, restocked);
        }

        this.Sale.Follow(bag);
    }

    /// <summary>Takes the server's answer to the side it names.</summary>
    public void Apply(in TradeBatchReply reply)
    {
        if (reply.Kind == TradeBatchKind.Sell)
        {
            this.Sale.Apply(in reply);
        }
        else
        {
            this.Cart.Apply(in reply);
        }
    }
}
