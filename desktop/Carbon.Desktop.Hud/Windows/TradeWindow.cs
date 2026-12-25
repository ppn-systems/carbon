// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Trade;
using Carbon.Desktop.Ui.Controls;
using Carbon.Items.Containers;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The trader window (ADR-025).</summary>
public sealed class TradeWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly ItemCardPopup _card = new(showValue: false);
    private readonly TradeModalWidget _widget = new();

    internal TradeWindow(HudSurface surface)
    {
        _surface = surface;
        this.Basket = new TradeBasket(surface.State.Marks.IsFavorite);
    }

    /// <summary>Gets the staged sell basket and buy cart (ADR-025 D18).</summary>
    public TradeBasket Basket { get; }

    /// <summary>Gets or sets the bag slot being dragged towards the basket, or -1.</summary>
    public int DragSlot { get; set; } = -1;

    /// <summary>Gets or sets the first visible row of the trader's stock list.</summary>
    public int StockScrollOffset { get; set; }

    internal override bool IsCarryingStack => this.DragSlot >= 0;

    internal override void OnClosed() => this.DragSlot = -1;

    private TraderView? _view;

    /// <summary>Gets what the open window shows, or <see langword="null"/> while it is closed.</summary>
    public TraderView? Trader => this.IsOpen ? _view : null;

    /// <summary>Gets what the window draws: kept after it closed until its closing animation is over.</summary>
    public TraderView? Displayed => _view;

    /// <summary>Shows <paramref name="view"/> in the window, opening it, or closes it for <see langword="null"/>.</summary>
    public void Show(TraderView? view)
    {
        if (view is null)
        {
            this.Registry.Close(this);
            return;
        }

        _view = view;
        this.Registry.Open(this);
    }

    internal override void OnFadeEnded() => _view = null;

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (this.Displayed is TraderView trader)
        {
            _widget.Render(in f, trader, this.Basket, this.DragSlot, this.StockScrollOffset, state.PointerDown);
            if (this.DragSlot < 0 && f.Mouse is { } mouse &&
                TradeModalWidget.TryGetHovered(mouse, trader, f.World, f.ViewportWidth, f.ViewportHeight, this.StockScrollOffset, out ItemSlot item, out RectangleF anchor, out int bagSlot))
            {
                _card.Render(in f, in item, in anchor, bagSlot);
            }
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => TradeModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => TradeModalWidget.ContainsPoint(mouse, width, height);

    /// <summary>Scrolls the active trader's stock list up or down.</summary>
    public void ScrollTradeStock(int delta, int totalItems)
    {
        int maxScroll = Math.Max(0, totalItems - TradeModalLayout.MaxStockRows);
        this.StockScrollOffset = Math.Clamp(this.StockScrollOffset + delta, 0, maxScroll);
    }

    /// <summary>
    /// Follows the pointer on the scroll bars of the goods and of the sale, in canvas units. Returns whether the pointer is
    /// theirs, so that nothing under them takes it.
    /// </summary>
    public bool HandleScrollBars(Vector2 mouse, bool pressed, bool down, int width, int height)
    {
        if (this.Trader is not { } trader)
        {
            return false;
        }

        TradeBasket basket = this.Basket;
        TradeModalLayout layout = TradeModalWidget.Layout(width, height, trader, basket, this.StockScrollOffset);
        bool taken = _widget.ScrollBars.HandlePointer(in layout, mouse, pressed, down, out int firstStock, out int firstSale);
        if (taken)
        {
            this.StockScrollOffset = firstStock;
            basket.ScrollSell(firstSale - layout.FirstSale, TradeModalLayout.MaxSaleRows);
        }

        return taken;
    }

    internal override bool HandleWheel(in HudPointer p, int notches)
    {
        if (this.Trader is { } trader)
        {
            TradeBasket basket = this.Basket;
            TradeModalLayout layout = TradeModalWidget.Layout(p.ViewportWidth, p.ViewportHeight, trader, basket, this.StockScrollOffset);
            if (layout.Sale.Contains(p.Mouse))
            {
                basket.ScrollSell(notches, TradeModalLayout.MaxSaleRows);
            }
            else
            {
                this.ScrollTradeStock(notches, trader.ItemIds.Length);
            }
        }

        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        if (this.Trader is not { } trader)
        {
            return;
        }

        TradeBasket basket = this.Basket;
        TradeModalLayout layout = TradeModalWidget.Layout(width, height, trader, basket, this.StockScrollOffset);
        long balance = trader.UsesDiamonds ? world.LocalPlayerDiamonds : world.LocalPlayerGold;
        CollectGoodsFocus(targets, in layout, trader, basket, balance);

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (TradeWindowRules.IsBagSlotActive(trader, basket, in slots[i], i))
            {
                targets.Add(layout.BagCell(i));
            }
        }

        if (TradeWindowRules.BuysFromPlayers(trader))
        {
            CollectSaleFocus(targets, in layout, basket, balance);
        }

        if (TradeWindowRules.ShowsRepair(trader))
        {
            targets.Add(layout.Repair(trader.CanRepair));
        }

        if (trader.CanRepair)
        {
            targets.Add(layout.Enhance);
        }

        targets.Add(layout.Close);
    }

    private static void CollectGoodsFocus(HudFocusTargets targets, in TradeModalLayout layout, TraderView trader, TradeBasket basket, long balance)
    {
        for (int i = 0; i < layout.StockRows; i++)
        {
            int stock = layout.FirstStock + i;
            RectangleF row = layout.StockRow(i);
            if (!TradeWindowRules.IsSoldOut(trader, basket, stock))
            {
                targets.Add(row);
            }

            // The stepper of a row in the cart is always there, so keys can take units back.
            if (basket.InCartAt(stock) > 0)
            {
                RectangleF stepper = TradeModalLayout.StockStepper(in row);
                targets.Add(UiStepper.MinusRect(in stepper));
                targets.Add(UiStepper.PlusRect(in stepper, hasMax: false));
            }
        }

        if (layout.GoodsScroll)
        {
            RectangleF track = layout.GoodsTrack;
            targets.Add(TradeScrollBars.TopEnd(in track));
            targets.Add(TradeScrollBars.BottomEnd(in track));
        }

        CollectFooterFocus(targets, layout.ClearBuy, layout.Buy, basket.BuyLines.Count, basket.IsBuyPending, isBuy: true, basket.BuyTotal, balance);
    }

    private static void CollectSaleFocus(HudFocusTargets targets, in TradeModalLayout layout, TradeBasket basket, long balance)
    {
        if (TradeWindowRules.CanAddMaterials(basket))
        {
            targets.Add(layout.Materials);
        }

        for (int i = 0; i < layout.SaleRows; i++)
        {
            RectangleF row = layout.SaleRow(i);
            RectangleF stepper = TradeModalLayout.SaleStepper(in row);
            targets.Add(UiStepper.MinusRect(in stepper));
            targets.Add(UiStepper.PlusRect(in stepper, hasMax: false));
        }

        if (layout.SaleScroll)
        {
            RectangleF track = layout.SaleTrack;
            targets.Add(TradeScrollBars.TopEnd(in track));
            targets.Add(TradeScrollBars.BottomEnd(in track));
        }

        CollectFooterFocus(targets, layout.ClearSale, layout.Sell, basket.SellLines.Count, basket.IsSellPending, isBuy: false, basket.SellTotal, balance);
    }

    private static void CollectFooterFocus(HudFocusTargets targets, RectangleF clear, RectangleF action, int lines, bool isPending, bool isBuy, long total, long balance)
    {
        if (TradeWindowRules.CanClear(lines))
        {
            targets.Add(clear);
        }

        if (TradeWindowRules.CanCommit(lines, isPending, isBuy, total, balance))
        {
            targets.Add(action);
        }
    }
}
