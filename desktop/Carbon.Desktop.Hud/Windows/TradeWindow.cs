// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Contracts.Items;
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
public sealed class TradeWindow : HudServerWindow<TraderView>
{
    private readonly HudSurface _surface;
    private readonly ItemCardPopup _card = new(showValue: false);
    private readonly TradeModalWidget _widget = new();

    /// <summary>UI: how long a request for new stock may go unanswered before it is sent again.</summary>
    private static readonly TimeSpan s_restockRetry = TimeSpan.FromSeconds(5);

    private readonly ToastFeedWidget _toasts;
    private readonly RepairWindow _repair;
    private readonly SkillMasterWindow _skillMaster;
    private readonly ForgeWindow _forge;
    private readonly TimeProvider _time;
    private readonly TradeGestures _gestures;

    // Who was last asked for new stock, and when: an unanswered request is repeated, but not on every frame.
    private ulong _restockAskedOf;
    private long _restockAskedAt;

    internal TradeWindow(HudSurface surface, ToastFeedWidget toasts, RepairWindow repair, SkillMasterWindow skillMaster, ForgeWindow forge, TimeProvider time)
    {
        _surface = surface;
        _toasts = toasts;
        _repair = repair;
        _skillMaster = skillMaster;
        _forge = forge;
        _time = time;
        this.Basket = new TradeBasket(surface.State.Marks.IsFavorite);
        _gestures = new TradeGestures(this.Basket, time);
    }

    /// <summary>Gets the staged sell basket and buy cart (ADR-025 D18).</summary>
    public TradeBasket Basket { get; }

    /// <summary>Gets or sets the bag slot being dragged towards the basket, or -1.</summary>
    public int DragSlot { get; set; } = -1;

    /// <summary>Gets or sets the first visible row of the trader's stock list.</summary>
    public int StockScrollOffset { get; set; }

    internal override bool IsCarryingStack => this.DragSlot >= 0;

    internal override void OnClosed() => this.DragSlot = -1;

    internal override TraderView? Active(IWorldSession session) => session.Trading.ActiveTrader;

    internal override void Dismiss(IWorldSession session) => session.Trading.Close();

    internal override bool IsInReach(IWorldSession session, TraderView view) =>
        StationNpcReach.IsWithin(session, view.TraderNetworkId, StationNpcReach.TraderSlackPx);

    // What is staged follows the open trader and the bag; with no trader open everything staged goes back.
    internal override void Followed(IWorldSession session, TraderView? active)
    {
        if (active is null)
        {
            this.StockScrollOffset = 0;
        }
        else
        {
            this.StockScrollOffset = Math.Clamp(this.StockScrollOffset, 0, Math.Max(0, active.ItemIds.Length - TradeModalLayout.MaxStockRows));
            this.AskForRestock(session, active);
        }

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(bag);
        _gestures.Sync(active, bag, session.Trading);
        this.DragSlot = _gestures.DraggedSlot;
    }

    // The close button and a click outside close it; Repair and Enhance hand over to their windows (ADR-025 D17).
    internal override void HandleInput(IWorldSession session, in HudWindowInput input)
    {
        if (this.Content is not TraderView trader)
        {
            return;
        }

        Vector2 mouse = input.Mouse;
        int width = input.ViewportWidth;
        int height = input.ViewportHeight;
        if (input.LeftPressed && (this.HitCloseButton(mouse, width, height) || !this.Contains(mouse, width, height)))
        {
            this.Show(null);
            return;
        }

        // The bars of the two lists keep the pointer while it pages or drags them.
        if (this.HandleScrollBars(mouse, input.LeftPressed, input.LeftHeld, width, height))
        {
            return;
        }

        TradeWindowHit hit = TradeModalWidget.HitTest(mouse, trader, this.Basket, session, width, height, this.StockScrollOffset);
        if (input.LeftPressed && hit.Target == TradeWindowTarget.Repair)
        {
            if (trader.Kind == TraderKind.ScrollMerchant)
            {
                this.Show(null);
                _skillMaster.Open(trader.TraderNetworkId);
            }
            else
            {
                _repair.Open(RepairVenue.Blacksmith);
            }

            return;
        }

        if (input.LeftPressed && hit.Target == TradeWindowTarget.Enhance)
        {
            _ = _forge.TryOpen(session);
            return;
        }

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(bag);
        if (input.LeftPressed && hit.Target == TradeWindowTarget.SellMaterials)
        {
            if (this.Basket.Sale.AddRawMaterials(bag, trader, session.Items.Rules) == 0 && !this.Basket.Sale.IsPending)
            {
                _toasts.Push(GameText.Get("trade_basket.no_materials"), NoticeTone.Info);
            }

            return;
        }

        long balance = trader.UsesDiamonds ? session.LocalPlayerDiamonds : session.LocalPlayerGold;
        string? said = _gestures.Handle(hit, input.LeftPressed, input.LeftHeld, input.Shift, mouse, bag, trader, balance, session.Trading);
        this.DragSlot = _gestures.DraggedSlot;
        if (said is not null)
        {
            _toasts.Push(said, NoticeTone.Info);
        }
    }

    // The server sends stock only when asked, and answers only within its reach, which is shorter than the window's.
    // A wandering trader does not restock: its window counts to its departure.
    private void AskForRestock(IWorldSession session, TraderView active)
    {
        ulong trader = active.TraderNetworkId;
        if (!TradeWindowRules.BuysFromPlayers(active) || active.SecondsUntilRestock(_time.GetUtcNow()) != 0 ||
            !StationNpcReach.IsWithin(session, trader, slackPx: 0f))
        {
            return;
        }

        bool justAsked = trader == _restockAskedOf && _time.GetElapsedTime(_restockAskedAt) < s_restockRetry;
        if (!justAsked && session.Trading.TryOpen(trader))
        {
            _restockAskedOf = trader;
            _restockAskedAt = _time.GetTimestamp();
        }
    }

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
        if (this.Content is not { } trader)
        {
            return false;
        }

        TradeBasket basket = this.Basket;
        TradeModalLayout layout = TradeModalWidget.Layout(width, height, trader, basket, this.StockScrollOffset);
        bool taken = _widget.ScrollBars.HandlePointer(in layout, mouse, pressed, down, out int firstStock, out int firstSale);
        if (taken)
        {
            this.StockScrollOffset = firstStock;
            basket.Sale.ScrollBy(firstSale - layout.FirstSale, TradeModalLayout.MaxSaleRows);
        }

        return taken;
    }

    internal override bool HandleWheel(IWorldSession session, in HudWindowInput p, int notches)
    {
        if (this.Content is { } trader)
        {
            TradeBasket basket = this.Basket;
            TradeModalLayout layout = TradeModalWidget.Layout(p.ViewportWidth, p.ViewportHeight, trader, basket, this.StockScrollOffset);
            if (layout.Sale.Contains(p.Mouse))
            {
                basket.Sale.ScrollBy(notches, TradeModalLayout.MaxSaleRows);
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
        if (this.Content is not { } trader)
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
            if (basket.Cart.InCartAt(stock) > 0)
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

        CollectFooterFocus(targets, layout.ClearBuy, layout.Buy, basket.Cart.Lines.Count, basket.Cart.IsPending, isBuy: true, basket.Cart.Total, balance);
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

        CollectFooterFocus(targets, layout.ClearSale, layout.Sell, basket.Sale.Lines.Count, basket.Sale.IsPending, isBuy: false, basket.Sale.Total, balance);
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
