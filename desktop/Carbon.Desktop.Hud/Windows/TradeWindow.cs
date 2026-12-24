// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Tooltips;
using Carbon.Items.Catalog;
using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Trade;
using Carbon.Items.Containers;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The trader window (ADR-025).</summary>
public sealed class TradeWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly ItemCard _card = new(showValue: false);
    private readonly TradeModalWidget _widget = new();

    internal TradeWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Trade;

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        if (state.DisplayedTrader is TraderView trader)
        {
            _widget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.Art, f.ScreenProj, f.World, f.World, trader, state.TradeBasket, state.TradeDragSlot, f.ViewportWidth, f.ViewportHeight, f.Mouse, state.TradeStockScrollOffset, f.TransitionAlpha, state.PointerDown);
            if (state.TradeDragSlot < 0 && f.Mouse is { } mouse &&
                TradeModalWidget.TryGetHovered(mouse, trader, f.World, f.ViewportWidth, f.ViewportHeight, state.TradeStockScrollOffset, out ItemSlot item, out RectangleF anchor, out int bagSlot))
            {
                (float ox, float oy) = TradeModalLayout.Origin(f.ViewportWidth, f.ViewportHeight);
                RectangleF window = new(ox, oy, TradeModalLayout.PanelW, TradeModalLayout.PanelH);
                _card.Render(f.SpriteBatch, f.Geometry, f.Fonts, f.ScreenProj, f.World, in item, in anchor, in window, f.ViewportWidth, f.ViewportHeight, bagSlot);
            }
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => TradeModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => TradeModalWidget.ContainsPoint(mouse, width, height);

    /// <summary>Scrolls the active trader's stock list up or down.</summary>
    public void ScrollTradeStock(int delta, int totalItems)
    {
        int maxScroll = Math.Max(0, totalItems - TradeModalLayout.MaxStockRows);
        _surface.State.TradeStockScrollOffset = Math.Clamp(_surface.State.TradeStockScrollOffset + delta, 0, maxScroll);
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        if (_surface.State.Trader is not { } trader)
        {
            return;
        }

        TradeModalLayout layout = TradeModalLayout.BuildLayout(width, height, trader.ItemIds.Length, _surface.State.TradeStockScrollOffset);
        TradeBasket basket = _surface.State.TradeBasket;
        CollectStockFocus(targets, in layout, trader, basket);

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (TradeModalWidget.IsBagSlotActive(trader, basket, in slots[i], i))
            {
                targets.Add(layout.BagCell(i));
            }
        }

        long balance = trader.UsesDiamonds ? world.LocalPlayerDiamonds : world.LocalPlayerGold;
        CollectCardFocus(targets, layout.CartCard, basket.BuyLines.Count, basket.IsBuyPending, isBuy: true, basket.BuyTotal, balance);
        if (TradeModalWidget.BuysFromPlayers(trader))
        {
            CollectCardFocus(targets, layout.SellCard, basket.SellLines.Count, basket.IsSellPending, isBuy: false, basket.SellTotal, balance);
            if (TradeModalWidget.CanAddMaterials(basket))
            {
                targets.Add(TradeModalLayout.MaterialsRect(layout.SellCard));
            }
        }

        if (TradeModalWidget.ShowsRepair(trader))
        {
            targets.Add(layout.RepairButton);
        }

        if (trader.CanRepair)
        {
            targets.Add(layout.EnhanceButton);
        }

        targets.Add(layout.CloseButton);
    }

    private static void CollectStockFocus(HudFocusTargets targets, in TradeModalLayout layout, TraderView trader, TradeBasket basket)
    {
        if (layout.HasScrollbar)
        {
            targets.Add(layout.ScrollUpButton);
            targets.Add(layout.ScrollDownButton);
        }

        for (int i = 0; i < layout.VisibleStock; i++)
        {
            if (!TradeModalWidget.IsSoldOut(trader, basket, layout.ScrollOffset + i))
            {
                targets.Add(layout.StockRow(i));
            }
        }
    }

    private static void CollectCardFocus(HudFocusTargets targets, RectangleF card, int lines, bool isPending, bool isBuy, long total, long balance)
    {
        if (lines > TradeModalWidget.VisibleLines)
        {
            targets.Add(TradeModalLayout.LinesUpRect(card, isBuy));
            targets.Add(TradeModalLayout.LinesDownRect(card, isBuy));
        }

        for (int i = 0; i < Math.Min(TradeModalWidget.VisibleLines, lines); i++)
        {
            RectangleF line = TradeModalLayout.LineRect(card, i);
            targets.Add(TradeModalLayout.MinusRect(line));
            targets.Add(TradeModalLayout.PlusRect(line));
        }

        if (TradeModalWidget.CanClear(lines))
        {
            targets.Add(TradeModalLayout.ClearRect(card));
        }

        if (TradeModalWidget.CanCommit(lines, isPending, isBuy, total, balance))
        {
            targets.Add(TradeModalLayout.ActionRect(card));
        }
    }
}
