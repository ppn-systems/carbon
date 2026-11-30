// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Rendering.Hud.Repair;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Rendering.Hud.Trade;

/// <summary>
/// Trader window (ADR-025): the trader's stock on the left (icon, name, price, units left), the player's bag on the right
/// (icon, quantity, what the trader pays), the wallet and the restock countdown. Below them sit the buy cart and the
/// "To sell" basket (D18): a click on stock adds it to the cart, a click or a drag on a bag item moves it to the basket,
/// each line has −/+ and a subtotal, and only the Buy and Sell buttons send anything. Everything priced comes from the
/// server's <c>TraderStock</c>. Nine-slice skinned (ADR-008), three passes like the other HUD windows.
/// <para>
/// A blacksmith (<see cref="TraderView.CanRepair"/>) adds two footer buttons. <b>Repair</b> opens the repair window at
/// the blacksmith (<see cref="RepairModalWidget"/>, ADR-028). <b>Enhance</b> hands off
/// to the forge enhancement window (ADR-024); this window never enhances itself.
/// </para>
/// </summary>
public static class TradeModalWidget
{
    /// <summary>Most stock rows shown at once before scrolling.</summary>
    public const int MaxStockRows = 8;

    /// <summary>Basket or cart lines shown at once (the rest are summarized as "+N more").</summary>
    public const int VisibleLines = 3;

    private const float PanelW = 760f;
    private const float PanelH = 652f;
    private const float RowH = 40f;
    private const float RowGap = 3f;
    private const float Cell = 50f;
    private const int BagColumns = 6;
    private const float ButtonW = 112f;
    private const float ButtonH = 28f;
    private const float TopCardH = 404f;
    private const float BasketY = 456f;
    private const float BasketH = 148f;
    private const float LineH = 23f;
    private const float LineStep = 25f;
    private const float ActionW = 90f;
    private const float ClearW = 64f;

    private static readonly ColorRgba s_gold = new(251, 191, 36, 255);
    private static readonly ColorRgba s_soldOut = new(148, 64, 64, 255);
    private static readonly ColorRgba s_reserved = new(251, 146, 60, 255);
    private static readonly ColorRgba s_warning = new(251, 146, 60, 255);
    private static readonly ColorRgba s_backdrop = new(4, 6, 12, 120);
    private static readonly ColorRgba s_closeHover = new(158, 46, 52, 245);
    private static readonly ColorRgba s_gaugeTrack = new(10, 14, 22, 230);
    private static readonly ColorRgba s_gaugeFill = new(16, 185, 129, 230);
    private static readonly ColorRgba s_scrollTrackFill = new(12, 16, 26, 220);
    private static readonly ColorRgba s_bagDimOverlay = new(8, 10, 14, 140);

    private readonly record struct TradeModalLayout(
        float Ox,
        float Oy,
        int TotalStock,
        int ScrollOffset,
        int VisibleStock,
        RectangleF CartCard,
        RectangleF SellCard,
        RectangleF CloseButton,
        RectangleF RepairButton,
        RectangleF EnhanceButton,
        RectangleF ScrollUpButton,
        RectangleF ScrollDownButton,
        RectangleF ScrollTrack,
        RectangleF ScrollThumb)
    {
        public bool HasScrollbar => this.TotalStock > MaxStockRows;

        public RectangleF StockRow(int visibleIndex) =>
            new(this.Ox + 24f, this.Oy + 74f + (visibleIndex * (RowH + RowGap)), 360f, RowH);

        public RectangleF BagCell(int bagSlot) =>
            new(this.Ox + 432f + (bagSlot % BagColumns * (Cell + 1f)), this.Oy + 74f + (bagSlot / BagColumns * (Cell + 1f)), Cell, Cell);
    }

    private readonly record struct BasketCardSpec(
        RectangleF Card,
        string Title,
        IReadOnlyList<TradeBasketLine> Lines,
        long Total,
        bool IsBuy,
        bool PricesChanged,
        bool IsPending,
        bool NeedsEnhancedConfirm);

    /// <summary>Gets whether a point is inside the window.</summary>
    public static bool ContainsPoint(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        return new RectangleF(ox, oy, PanelW, PanelH).Contains(mouse);
    }

    /// <summary>Gets whether the close button was hit.</summary>
    public static bool TryHitTestCloseButton(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        return CloseRect(ox, oy).Contains(mouse);
    }

    /// <summary>Gets what the cursor is over: a button, a line control, a stock row, an occupied bag cell or a card.</summary>
    public static TradeWindowHit HitTest(Vector2 mouse, TraderView trader, TradeBasket basket, IWorldInventoryView world, int viewportWidth, int viewportHeight, int stockScrollOffset = 0)
    {
        ArgumentNullException.ThrowIfNull(trader);
        ArgumentNullException.ThrowIfNull(basket);
        ArgumentNullException.ThrowIfNull(world);

        TradeModalLayout layout = BuildLayout(viewportWidth, viewportHeight, trader.ItemIds.Length, stockScrollOffset);
        if (TryHitTestFooter(mouse, trader, in layout, out TradeWindowHit footerHit))
        {
            return footerHit;
        }

        if (TryHitTestCard(mouse, layout.CartCard, basket.BuyLines, TradeWindowTarget.BuyButton, TradeWindowTarget.ClearBuy, TradeWindowTarget.BuyMinus, TradeWindowTarget.BuyPlus, out TradeWindowHit cartHit))
        {
            return cartHit;
        }

        if (TryHitTestCard(mouse, layout.SellCard, basket.SellLines, TradeWindowTarget.SellButton, TradeWindowTarget.ClearSell, TradeWindowTarget.SellMinus, TradeWindowTarget.SellPlus, out TradeWindowHit sellHit))
        {
            return sellHit;
        }

        if (TryHitTestStock(mouse, in layout, out TradeWindowHit stockHit))
        {
            return stockHit;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        if (TryHitTestBag(mouse, in layout, slots, out TradeWindowHit bagHit))
        {
            return bagHit;
        }

        return layout.SellCard.Contains(mouse) ? new TradeWindowHit(TradeWindowTarget.SellArea)
            : layout.CartCard.Contains(mouse) ? new TradeWindowHit(TradeWindowTarget.BuyArea)
            : TradeWindowHit.None;
    }

    /// <summary>
    /// Draws the window over a dimmed screen, in three passes (skin, geometry, text), then the item being dragged
    /// (<paramref name="draggedSlot"/>, a bag slot, or -1) under the cursor.
    /// </summary>
    public static void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        CarbonUiSkin skin,
        BitmapFont font,
        IVectorArtStore? art,
        Matrix4x4 screenProj,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        TraderView trader,
        TradeBasket basket,
        int draggedSlot,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        int stockScrollOffset = 0)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(economy);
        ArgumentNullException.ThrowIfNull(trader);
        ArgumentNullException.ThrowIfNull(basket);

        TradeModalLayout layout = BuildLayout(viewportWidth, viewportHeight, trader.ItemIds.Length, stockScrollOffset);
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);

        geometryBatch.Begin(screenProj);
        geometryBatch.FillRectangle(new RectangleF(0f, 0f, viewportWidth, viewportHeight), s_backdrop);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawSkin(spriteBatch, skin, in layout, slots, trader, basket, mouse);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        DrawGeometry(geometryBatch, in layout, slots, trader, basket, art);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        DrawText(spriteBatch, font, in layout, slots, inventory, economy, trader, basket);
        spriteBatch.End();

        if (draggedSlot >= 0 && mouse.HasValue && art is not null &&
            (uint)draggedSlot < PlayerInventoryLayout.BagLimit &&
            art.TryGetItem(slots[draggedSlot].ItemId, out CompiledItemVectorArt? icon))
        {
            geometryBatch.Begin(screenProj);
            VectorRigRenderer.DrawItemIcon(geometryBatch, icon, mouse.Value, 28f);
            geometryBatch.End();
        }
    }

    private static TradeModalLayout BuildLayout(int viewportWidth, int viewportHeight, int totalStock, int stockScrollOffset)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        int scroll = ClampScroll(stockScrollOffset, totalStock);
        int visible = Math.Min(MaxStockRows, Math.Max(0, totalStock - scroll));

        RectangleF scrollUp = new(ox + 388f, oy + 74f, 16f, 18f);
        RectangleF scrollDown = new(ox + 388f, oy + 74f + ((MaxStockRows - 1) * (RowH + RowGap)) + RowH - 18f, 16f, 18f);
        float trackTop = scrollUp.Bottom + 4f;
        float trackH = Math.Max(16f, scrollDown.Y - 4f - trackTop);
        RectangleF scrollTrack = new(scrollUp.X + 5f, trackTop, 6f, trackH);

        int maxScroll = Math.Max(0, totalStock - MaxStockRows);
        float thumbH = totalStock > 0 ? Math.Max(18f, trackH * (MaxStockRows / (float)totalStock)) : trackH;
        float frac = maxScroll > 0 ? scroll / (float)maxScroll : 0f;
        RectangleF scrollThumb = new(scrollTrack.X, trackTop + ((trackH - thumbH) * frac), scrollTrack.Width, thumbH);

        return new TradeModalLayout(
            ox,
            oy,
            totalStock,
            scroll,
            visible,
            new RectangleF(ox + 16f, oy + BasketY, 396f, BasketH),
            new RectangleF(ox + 422f, oy + BasketY, 322f, BasketH),
            CloseRect(ox, oy),
            new RectangleF(ox + PanelW - 24f - (ButtonW * 2f), oy + PanelH - 44f, ButtonW, ButtonH),
            new RectangleF(ox + PanelW - 16f - ButtonW, oy + PanelH - 44f, ButtonW, ButtonH),
            scrollUp,
            scrollDown,
            scrollTrack,
            scrollThumb);
    }

    private static bool TryHitTestFooter(Vector2 mouse, TraderView trader, in TradeModalLayout layout, out TradeWindowHit hit)
    {
        if (trader.CanRepair && layout.RepairButton.Contains(mouse))
        {
            hit = new TradeWindowHit(TradeWindowTarget.Repair);
            return true;
        }

        if (trader.CanRepair && layout.EnhanceButton.Contains(mouse))
        {
            hit = new TradeWindowHit(TradeWindowTarget.Enhance);
            return true;
        }

        hit = TradeWindowHit.None;
        return false;
    }

    private static bool TryHitTestCard(
        Vector2 mouse,
        RectangleF card,
        IReadOnlyList<TradeBasketLine> lines,
        TradeWindowTarget actionTarget,
        TradeWindowTarget clearTarget,
        TradeWindowTarget minusTarget,
        TradeWindowTarget plusTarget,
        out TradeWindowHit hit)
    {
        if (ActionRect(card).Contains(mouse))
        {
            hit = new TradeWindowHit(actionTarget);
            return true;
        }

        if (ClearRect(card).Contains(mouse))
        {
            hit = new TradeWindowHit(clearTarget);
            return true;
        }

        for (int i = 0; i < Math.Min(VisibleLines, lines.Count); i++)
        {
            RectangleF line = LineRect(card, i);
            if (MinusRect(line).Contains(mouse))
            {
                hit = new TradeWindowHit(minusTarget, i);
                return true;
            }

            if (PlusRect(line).Contains(mouse))
            {
                hit = new TradeWindowHit(plusTarget, i);
                return true;
            }
        }

        hit = TradeWindowHit.None;
        return false;
    }

    private static bool TryHitTestStock(Vector2 mouse, in TradeModalLayout layout, out TradeWindowHit hit)
    {
        if (layout.HasScrollbar)
        {
            if (layout.ScrollUpButton.Contains(mouse))
            {
                hit = new TradeWindowHit(TradeWindowTarget.StockScrollUp);
                return true;
            }

            if (layout.ScrollDownButton.Contains(mouse))
            {
                hit = new TradeWindowHit(TradeWindowTarget.StockScrollDown);
                return true;
            }
        }

        for (int i = 0; i < layout.VisibleStock; i++)
        {
            if (layout.StockRow(i).Contains(mouse))
            {
                hit = new TradeWindowHit(TradeWindowTarget.Stock, layout.ScrollOffset + i);
                return true;
            }
        }

        hit = TradeWindowHit.None;
        return false;
    }

    private static bool TryHitTestBag(Vector2 mouse, in TradeModalLayout layout, ReadOnlySpan<ItemSlot> slots, out TradeWindowHit hit)
    {
        for (int s = 0; s < PlayerInventoryLayout.BagLimit; s++)
        {
            if (!slots[s].IsEmpty && layout.BagCell(s).Contains(mouse))
            {
                hit = new TradeWindowHit(TradeWindowTarget.Bag, s);
                return true;
            }
        }

        hit = TradeWindowHit.None;
        return false;
    }

    /// <summary>Pass 1: frames, rows, cells and buttons.</summary>
    private static void DrawSkin(
        SpriteBatch spriteBatch,
        CarbonUiSkin skin,
        in TradeModalLayout layout,
        ReadOnlySpan<ItemSlot> slots,
        TraderView trader,
        TradeBasket basket,
        Vector2? mouse)
    {
        skin.DrawWindow(spriteBatch, new RectangleF(layout.Ox, layout.Oy, PanelW, PanelH), CarbonUiPalette.BorderOuter, bodyAlpha: 246);
        skin.DrawCard(spriteBatch, new RectangleF(layout.Ox + 16f, layout.Oy + 44f, 396f, TopCardH), CarbonUiPalette.BorderSubtle, bodyAlpha: 236);
        skin.DrawCard(spriteBatch, new RectangleF(layout.Ox + 422f, layout.Oy + 44f, 322f, TopCardH), CarbonUiPalette.BorderSubtle, bodyAlpha: 236);

        RectangleF close = layout.CloseButton;
        skin.DrawButton(spriteBatch, in close, Hover(mouse, close) ? s_closeHover : CarbonUiPalette.DangerFill, CarbonUiPalette.DangerBorder);

        for (int i = 0; i < layout.VisibleStock; i++)
        {
            int idx = layout.ScrollOffset + i;
            RectangleF row = layout.StockRow(i);
            bool soldOut = trader.Remaining[idx] - basket.InCartAt(idx) <= 0;
            bool hover = !soldOut && Hover(mouse, row);
            skin.DrawSlot(
                spriteBatch,
                in row,
                hover ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill,
                hover ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);
        }

        if (layout.HasScrollbar)
        {
            RectangleF up = layout.ScrollUpButton;
            RectangleF down = layout.ScrollDownButton;
            skin.DrawButton(spriteBatch, in up, Hover(mouse, up) ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill, CarbonUiPalette.BorderSubtle);
            skin.DrawButton(spriteBatch, in down, Hover(mouse, down) ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill, CarbonUiPalette.BorderSubtle);
        }

        for (int s = 0; s < PlayerInventoryLayout.BagLimit; s++)
        {
            RectangleF cell = layout.BagCell(s);
            bool hover = IsBagSlotActive(trader, basket, in slots[s], s) && Hover(mouse, cell);
            skin.DrawSlot(
                spriteBatch,
                in cell,
                hover ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill,
                hover ? CarbonUiPalette.BorderActive : basket.ReservedAt(s) > 0 ? s_reserved : CarbonUiPalette.BorderSubtle);
        }

        DrawCardSkin(spriteBatch, skin, layout.CartCard, basket.BuyLines.Count, basket.BuyLines.Count > 0 && !basket.IsBuyPending, mouse);
        DrawCardSkin(spriteBatch, skin, layout.SellCard, basket.SellLines.Count, basket.SellLines.Count > 0 && !basket.IsSellPending, mouse);

        if (trader.CanRepair)
        {
            RectangleF repair = layout.RepairButton;
            skin.DrawButton(
                spriteBatch,
                in repair,
                Hover(mouse, repair) ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill,
                Hover(mouse, repair) ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderSubtle);
            RectangleF enhance = layout.EnhanceButton;
            skin.DrawButton(spriteBatch, in enhance, Hover(mouse, enhance) ? CarbonUiPalette.ConfirmHoverFill : CarbonUiPalette.ConfirmFill, CarbonUiPalette.ConfirmBorder);
        }
    }

    private static void DrawCardSkin(SpriteBatch spriteBatch, CarbonUiSkin skin, RectangleF card, int lines, bool canCommit, Vector2? mouse)
    {
        skin.DrawCard(spriteBatch, in card, CarbonUiPalette.BorderSubtle, bodyAlpha: 236);
        for (int i = 0; i < Math.Min(VisibleLines, lines); i++)
        {
            RectangleF line = LineRect(card, i);
            skin.DrawSlot(spriteBatch, in line, CarbonUiPalette.SlotFill, CarbonUiPalette.BorderSubtle);
            RectangleF minus = MinusRect(line);
            RectangleF plus = PlusRect(line);
            skin.DrawButton(spriteBatch, in minus, Hover(mouse, minus) ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill, CarbonUiPalette.BorderSubtle);
            skin.DrawButton(spriteBatch, in plus, Hover(mouse, plus) ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill, CarbonUiPalette.BorderSubtle);
        }

        RectangleF clear = ClearRect(card);
        skin.DrawButton(spriteBatch, in clear, Hover(mouse, clear) && lines > 0 ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill, CarbonUiPalette.BorderSubtle);
        RectangleF action = ActionRect(card);
        skin.DrawButton(
            spriteBatch,
            in action,
            !canCommit ? CarbonUiPalette.SlotFill : Hover(mouse, action) ? CarbonUiPalette.ConfirmHoverFill : CarbonUiPalette.ConfirmFill,
            canCommit ? CarbonUiPalette.ConfirmBorder : CarbonUiPalette.BorderSubtle);
    }

    /// <summary>Pass 2: item icons, coins, the stock gauges, scrollbar and reserved markers.</summary>
    private static void DrawGeometry(
        GeometryBatch batch,
        in TradeModalLayout layout,
        ReadOnlySpan<ItemSlot> slots,
        TraderView trader,
        TradeBasket basket,
        IVectorArtStore? art)
    {
        CompiledItemVectorArt? coin = null;
        _ = art?.TryGetUiIcon("coin", out coin);

        for (int i = 0; i < layout.VisibleStock; i++)
        {
            int idx = layout.ScrollOffset + i;
            RectangleF row = layout.StockRow(i);
            if (art is not null && art.TryGetItem(trader.ItemIds[idx], out CompiledItemVectorArt? icon))
            {
                VectorRigRenderer.DrawItemIcon(batch, icon, new Vector2(row.X + 20f, row.Y + (row.Height * 0.5f)), 26f);
            }

            if (coin is not null)
            {
                VectorRigRenderer.DrawItemIcon(batch, coin, new Vector2(row.X + 258f, row.Y + (row.Height * 0.5f)), 14f);
            }

            int left = Math.Max(0, trader.Remaining[idx] - basket.InCartAt(idx));
            float frac = trader.Stocked[idx] == 0 ? 0f : left / (float)trader.Stocked[idx];
            RectangleF gauge = new(row.X + 44f, row.Y + row.Height - 6f, 144f, 3f);
            batch.FillRectangle(gauge, s_gaugeTrack);
            batch.FillRectangle(new RectangleF(gauge.X, gauge.Y, gauge.Width * frac, gauge.Height), left == 0 ? s_soldOut : s_gaugeFill);
            if (basket.InCartAt(idx) > 0)
            {
                batch.FillRectangle(new RectangleF(row.X, row.Y + 4f, 3f, row.Height - 8f), s_reserved);
            }
        }

        if (layout.HasScrollbar)
        {
            batch.FillRectangle(layout.ScrollTrack, s_scrollTrackFill);
            batch.FillRectangle(layout.ScrollThumb, CarbonUiPalette.BorderActive);
        }

        for (int s = 0; s < PlayerInventoryLayout.BagLimit; s++)
        {
            if (!slots[s].IsEmpty && art is not null && art.TryGetItem(slots[s].ItemId, out CompiledItemVectorArt? icon))
            {
                RectangleF cell = layout.BagCell(s);
                VectorRigRenderer.DrawItemIcon(batch, icon, new Vector2(cell.X + (cell.Width * 0.5f), cell.Y + 20f), 24f);
                if (!IsBagSlotActive(trader, basket, in slots[s], s))
                {
                    batch.FillRectangle(cell, s_bagDimOverlay);
                }
            }
        }

        DrawLineIcons(batch, art, layout.CartCard, basket.BuyLines);
        DrawLineIcons(batch, art, layout.SellCard, basket.SellLines);
        if (coin is not null)
        {
            VectorRigRenderer.DrawItemIcon(batch, coin, new Vector2(layout.Ox + 32f, layout.Oy + PanelH - 30f), 18f);
        }
    }

    private static void DrawLineIcons(GeometryBatch batch, IVectorArtStore? art, RectangleF card, IReadOnlyList<TradeBasketLine> lines)
    {
        for (int i = 0; i < Math.Min(VisibleLines, lines.Count); i++)
        {
            RectangleF line = LineRect(card, i);
            if (art is not null && art.TryGetItem(lines[i].ItemId, out CompiledItemVectorArt? icon))
            {
                VectorRigRenderer.DrawItemIcon(batch, icon, new Vector2(line.X + 12f, line.Y + (line.Height * 0.5f)), 18f);
            }
        }
    }

    /// <summary>Pass 3: labels.</summary>
    private static void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in TradeModalLayout layout,
        ReadOnlySpan<ItemSlot> slots,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        TraderView trader,
        TradeBasket basket)
    {
        DrawHeaderText(spriteBatch, font, in layout, trader);
        DrawStockText(spriteBatch, font, in layout, inventory, economy, trader, basket);
        DrawBagText(spriteBatch, font, in layout, slots, trader, basket);

        long gold = economy.LocalPlayerGold;
        BasketCardSpec buySpec = new(layout.CartCard, GameText.Get("trade_basket.cart"), basket.BuyLines, basket.BuyTotal, true, basket.BuyPricesChanged, basket.IsBuyPending, false);
        BasketCardSpec sellSpec = new(layout.SellCard, GameText.Get("trade_basket.to_sell"), basket.SellLines, basket.SellTotal, false, basket.SellPricesChanged, basket.IsSellPending, basket.SellNeedsEnhancedConfirm);
        DrawCardText(spriteBatch, font, inventory, in buySpec, gold);
        DrawCardText(spriteBatch, font, inventory, in sellSpec, gold);

        DrawFooterText(spriteBatch, font, in layout, trader, gold);
    }

    private static void DrawHeaderText(SpriteBatch spriteBatch, BitmapFont font, in TradeModalLayout layout, TraderView trader)
    {
        ColorRgba black = CarbonUiPalette.TextOutline;
        spriteBatch.DrawOutlinedString(font, Title(trader.Kind), new Vector2(layout.Ox + 18f, layout.Oy + 13f), CarbonUiPalette.TextWarm, black, 1, 1f);
        int seconds = trader.SecondsUntilRestock(DateTimeOffset.UtcNow);
        string restock = GameText.Format("trade.restock_in", new TextArg("time", DurationTextFormatter.FormatClock(seconds)));
        spriteBatch.DrawOutlinedString(font, restock, new Vector2(layout.Ox + PanelW - 60f - Width(font, restock, 1f), layout.Oy + 14f), CarbonUiPalette.TextMuted, black, 1, 1f);
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, "X", layout.CloseButton, CarbonUiPalette.TextPrimary, black, 1f);
    }

    private static void DrawStockText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in TradeModalLayout layout,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        TraderView trader,
        TradeBasket basket)
    {
        ColorRgba black = CarbonUiPalette.TextOutline;
        spriteBatch.DrawOutlinedString(font, GameText.Get("trade.stock"), new Vector2(layout.Ox + 26f, layout.Oy + 52f), CarbonUiPalette.TextMuted, black, 1, 1f);

        for (int i = 0; i < layout.VisibleStock; i++)
        {
            int idx = layout.ScrollOffset + i;
            RectangleF row = layout.StockRow(i);
            int left = trader.Remaining[idx] - basket.InCartAt(idx);
            bool soldOut = left <= 0;
            string name = CarbonUiSkin.TruncateToWidth(font, inventory.Items.GetDisplayName(trader.ItemIds[idx]), 144f, 1f);
            spriteBatch.DrawOutlinedString(font, name, new Vector2(row.X + 44f, row.Y + 7f), soldOut ? CarbonUiPalette.TextMuted : CarbonUiPalette.TextPrimary, black, 1, 1f);
            string leftText = trader.Remaining[idx] == 0
                ? GameText.Get("trade.sold_out")
                : GameText.Format("trade.left", new TextArg("count", Math.Max(0, left)));
            spriteBatch.DrawOutlinedString(font, leftText, new Vector2(row.X + 192f, row.Y + 12f), soldOut ? s_soldOut : CarbonUiPalette.TextMuted, black, 1, 1f);
            spriteBatch.DrawOutlinedString(
                font,
                trader.UnitPrices[idx].ToString("N0", CultureInfo.InvariantCulture),
                new Vector2(row.X + 270f, row.Y + 12f),
                economy.LocalPlayerGold >= trader.UnitPrices[idx] ? s_gold : CarbonUiPalette.DangerBorder,
                black,
                1,
                1f);
        }

        if (layout.HasScrollbar)
        {
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, "^", layout.ScrollUpButton, CarbonUiPalette.TextPrimary, black, 0.9f);
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, "v", layout.ScrollDownButton, CarbonUiPalette.TextPrimary, black, 0.9f);
        }
    }

    private static void DrawBagText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in TradeModalLayout layout,
        ReadOnlySpan<ItemSlot> slots,
        TraderView trader,
        TradeBasket basket)
    {
        ColorRgba black = CarbonUiPalette.TextOutline;
        spriteBatch.DrawOutlinedString(font, GameText.Get("trade.your_bag"), new Vector2(layout.Ox + 432f, layout.Oy + 52f), CarbonUiPalette.TextMuted, black, 1, 1f);

        for (int s = 0; s < PlayerInventoryLayout.BagLimit; s++)
        {
            ItemSlot slot = slots[s];
            if (slot.IsEmpty)
            {
                continue;
            }

            RectangleF cell = layout.BagCell(s);
            int reserved = basket.ReservedAt(s);
            int shown = slot.Quantity - reserved;
            if (shown > 1 || (reserved > 0 && shown > 0))
            {
                spriteBatch.DrawOutlinedString(font, shown.ToString(CultureInfo.InvariantCulture), new Vector2(cell.X + 3f, cell.Y + 2f), reserved > 0 ? s_reserved : CarbonUiPalette.TextPrimary, black, 1, 0.8f);
            }

            int amount = trader.SellPriceOf(slot.ItemId);
            if (amount > 0)
            {
                string price = amount.ToString("N0", CultureInfo.InvariantCulture);
                spriteBatch.DrawOutlinedString(font, price, new Vector2(cell.X + cell.Width - 4f - Width(font, price, 0.8f), cell.Y + cell.Height - 18f), s_gold, black, 1, 0.8f);
            }
        }
    }

    private static void DrawFooterText(SpriteBatch spriteBatch, BitmapFont font, in TradeModalLayout layout, TraderView trader, long gold)
    {
        ColorRgba black = CarbonUiPalette.TextOutline;
        spriteBatch.DrawOutlinedString(font, gold.ToString("N0", CultureInfo.InvariantCulture), new Vector2(layout.Ox + 46f, layout.Oy + PanelH - 38f), s_gold, black, 1, 1f);
        if (trader.CanRepair)
        {
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("trade.repair"), layout.RepairButton, CarbonUiPalette.TextPrimary, black, 1f);
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("trade.enhance"), layout.EnhanceButton, CarbonUiPalette.TextPrimary, black, 1f);
        }
    }

    private static void DrawCardText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldInventoryView world,
        in BasketCardSpec spec,
        long gold)
    {
        ColorRgba black = CarbonUiPalette.TextOutline;
        RectangleF card = spec.Card;
        spriteBatch.DrawOutlinedString(font, spec.Title, new Vector2(card.X + 10f, card.Y + 6f), CarbonUiPalette.TextMuted, black, 1, 1f);

        for (int i = 0; i < Math.Min(VisibleLines, spec.Lines.Count); i++)
        {
            TradeBasketLine line = spec.Lines[i];
            RectangleF row = LineRect(card, i);
            RectangleF minus = MinusRect(row);
            string name = world.Items.GetDisplayName(line.ItemId);
            if (line.UpgradeLevel > 0)
            {
                name = GameText.Format("trade_basket.enhanced_name", new TextArg("name", name), new TextArg("level", line.UpgradeLevel));
            }

            float nameMax = minus.X - (row.X + 26f) - 6f;
            spriteBatch.DrawOutlinedString(
                font,
                CarbonUiSkin.TruncateToWidth(font, name, nameMax, 1f),
                new Vector2(row.X + 26f, row.Y + 3f),
                line.UpgradeLevel > 0 ? s_warning : CarbonUiPalette.TextPrimary,
                black,
                1,
                1f);
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, "-", minus, CarbonUiPalette.TextPrimary, black, 1f);
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, "+", PlusRect(row), CarbonUiPalette.TextPrimary, black, 1f);
            RectangleF qty = new(minus.Right, row.Y, PlusRect(row).X - minus.Right, row.Height);
            CarbonUiSkin.DrawCenteredText(spriteBatch, font, line.Quantity.ToString(CultureInfo.InvariantCulture), qty, CarbonUiPalette.TextPrimary, black, 1f);
            string subtotal = line.Subtotal.ToString("N0", CultureInfo.InvariantCulture);
            spriteBatch.DrawOutlinedString(font, subtotal, new Vector2(row.Right - 6f - Width(font, subtotal, 1f), row.Y + 3f), s_gold, black, 1, 1f);
        }

        (string? status, ColorRgba color) = ResolveCardStatus(in spec, gold);
        float statusY = spec.Lines.Count == 0 ? card.Y + 32f : card.Y + 26f + (VisibleLines * LineStep) + 1f;
        if (status is not null)
        {
            spriteBatch.DrawOutlinedString(font, CarbonUiSkin.TruncateToWidth(font, status, card.Width - 20f, 0.85f), new Vector2(card.X + 10f, statusY), color, black, 1, 0.85f);
        }

        RectangleF action = ActionRect(card);
        string totalText = GameText.Format("trade_basket.total", new TextArg("gold", spec.Total.ToString("N0", CultureInfo.InvariantCulture)));
        spriteBatch.DrawOutlinedString(
            font,
            CarbonUiSkin.TruncateToWidth(font, totalText, ClearRect(card).X - card.X - 16f, 1f),
            new Vector2(card.X + 10f, action.Y + 5f),
            spec.IsBuy && spec.Total > gold ? CarbonUiPalette.DangerBorder : s_gold,
            black,
            1,
            1f);
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("trade_basket.clear"), ClearRect(card), spec.Lines.Count > 0 ? CarbonUiPalette.TextPrimary : CarbonUiPalette.TextMuted, black, 0.9f);
        bool confirm = spec.PricesChanged || (!spec.IsBuy && spec.NeedsEnhancedConfirm);
        string label = GameText.Get(confirm ? "trade_basket.confirm" : spec.IsBuy ? "trade_basket.buy" : "trade_basket.sell");
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, label, action, spec.Lines.Count > 0 && !spec.IsPending ? CarbonUiPalette.TextPrimary : CarbonUiPalette.TextMuted, black, 1f);
    }

    private static (string? Status, ColorRgba Color) ResolveCardStatus(in BasketCardSpec spec, long gold) =>
        spec.Lines.Count == 0
            ? (GameText.Get(spec.IsBuy ? "trade_basket.empty_cart" : "trade_basket.empty_sell"), CarbonUiPalette.TextMuted)
            : spec.IsPending ? (GameText.Get("trade_basket.waiting"), CarbonUiPalette.TextMuted)
            : spec.PricesChanged ? (GameText.Get("trade_basket.prices_changed"), s_warning)
            : !spec.IsBuy && spec.NeedsEnhancedConfirm ? (GameText.Get("trade_basket.enhanced_warning"), s_warning)
            : spec.IsBuy && spec.Total > gold ? (GameText.Get("trade_basket.not_enough_gold"), CarbonUiPalette.DangerBorder)
            : spec.Lines.Count > VisibleLines ? (GameText.Format("trade_basket.more", new TextArg("count", spec.Lines.Count - VisibleLines)), CarbonUiPalette.TextMuted)
            : (null, CarbonUiPalette.TextMuted);

    private static bool IsBagSlotActive(TraderView trader, TradeBasket basket, in ItemSlot slot, int bagSlot) =>
        !slot.IsEmpty && trader.SellPriceOf(slot.ItemId) > 0 && slot.Quantity > basket.ReservedAt(bagSlot);

    /// <summary>Gets the window title of a trader kind.</summary>
    public static string Title(TraderKind kind) => kind switch
    {
        TraderKind.Merchant => GameText.Get("trade.title_merchant"),
        TraderKind.Blacksmith => GameText.Get("trade.title_blacksmith"),
        TraderKind.OreBroker => GameText.Get("trade.title_ore_broker"),
        TraderKind.Provisioner => GameText.Get("trade.title_provisioner"),
        TraderKind.ScrollMerchant => GameText.Get("trade.title_scroll_merchant"),
        TraderKind.General or TraderKind.None or _ => GameText.Get("trade.title_general"),
    };

    private static bool Hover(Vector2? mouse, RectangleF rect) => mouse.HasValue && rect.Contains(mouse.Value);

    private static float Width(BitmapFont font, string text, float scale) =>
        font.MeasureString(text, TextLayoutOptions.Default, scale).Width;

    private static (float X, float Y) Origin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Max(0f, MathF.Floor((viewportHeight - PanelH) * 0.5f)));

    private static int ClampScroll(int scrollOffset, int totalStock)
    {
        int maxScroll = Math.Max(0, totalStock - MaxStockRows);
        return Math.Clamp(scrollOffset, 0, maxScroll);
    }

    private static RectangleF CloseRect(float ox, float oy) => new(ox + PanelW - 34f, oy + 10f, 24f, 24f);

    private static RectangleF LineRect(RectangleF card, int index) => new(card.X + 8f, card.Y + 26f + (index * LineStep), card.Width - 16f, LineH);

    private static RectangleF MinusRect(RectangleF line) => new(line.Right - 130f, line.Y + 2f, 20f, LineH - 4f);

    private static RectangleF PlusRect(RectangleF line) => new(line.Right - 76f, line.Y + 2f, 20f, LineH - 4f);

    private static RectangleF ActionRect(RectangleF card) => new(card.Right - 10f - ActionW, card.Bottom - 32f, ActionW, 24f);

    private static RectangleF ClearRect(RectangleF card) => new(card.Right - 16f - ActionW - ClearW, card.Bottom - 32f, ClearW, 24f);
}
