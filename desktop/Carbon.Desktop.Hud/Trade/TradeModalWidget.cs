// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud.Repair;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using static Carbon.Desktop.Hud.Trade.TradeModalLayout;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Hud.Trade;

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
    /// <summary>Basket or cart lines shown at once (the rest are summarized as "+N more").</summary>
    public const int VisibleLines = 3;

    private const float TopCardH = 404f;
    private const float Body = UiMetrics.BodyScale;
    private const float Caption = UiMetrics.CaptionScale;

    private static readonly ColorRgba s_gold = new(251, 191, 36, 255);
    private static readonly ColorRgba s_diamond = new(115, 222, 255, 255);
    private static readonly ColorRgba s_soldOut = new(148, 64, 64, 255);
    private static readonly ColorRgba s_reserved = new(251, 146, 60, 255);
    private static readonly ColorRgba s_warning = new(251, 146, 60, 255);
    private static readonly ColorRgba s_gaugeTrack = new(10, 14, 22, 230);
    private static readonly ColorRgba s_gaugeFill = new(16, 185, 129, 230);
    private static readonly ColorRgba s_scrollTrackFill = new(12, 16, 26, 220);
    private static readonly ColorRgba s_bagDimOverlay = new(8, 10, 14, 140);
    private static readonly CachedText s_restockText = new();
    private static readonly CachedLabel<(int Seconds, int Version, bool Departs)> s_restockLabel = new();
    private static readonly CachedText s_buyTotalText = new();
    private static readonly CachedText s_sellTotalText = new();
    private static readonly CachedLabel<(long Total, int Version)> s_buyTotalLabel = new();
    private static readonly CachedLabel<(long Total, int Version)> s_sellTotalLabel = new();
    private static readonly CachedText s_buyMoreText = new();
    private static readonly CachedText s_sellMoreText = new();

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

        if (BuysFromPlayers(trader) && TryHitTestCard(mouse, layout.SellCard, basket.SellLines, TradeWindowTarget.SellButton, TradeWindowTarget.ClearSell, TradeWindowTarget.SellMinus, TradeWindowTarget.SellPlus, out TradeWindowHit sellHit))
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

        return BuysFromPlayers(trader) && layout.SellCard.Contains(mouse) ? new TradeWindowHit(TradeWindowTarget.SellArea)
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
        NineSliceUiSkin skin,
        BitmapFont font,
        IVectorArtLibrary? art,
        Matrix4x4 screenProj,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        TraderView trader,
        TradeBasket basket,
        int draggedSlot,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        int stockScrollOffset = 0,
        float backdropFade = 1f,
        bool pointerDown = false)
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
        geometryBatch.FillRectangle(new RectangleF(0f, 0f, viewportWidth, viewportHeight), new ColorRgba(UiPalette.Scrim.R, UiPalette.Scrim.G, UiPalette.Scrim.B, ModalTransition.ScaleAlpha(UiPalette.Scrim.A, backdropFade)));
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        long balance = trader.UsesDiamonds ? economy.LocalPlayerDiamonds : economy.LocalPlayerGold;
        DrawSkin(spriteBatch, skin, in layout, slots, trader, basket, mouse, pointerDown, balance);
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

    private static bool TryHitTestFooter(Vector2 mouse, TraderView trader, in TradeModalLayout layout, out TradeWindowHit hit)
    {
        if ((trader.CanRepair || trader.Kind == TraderKind.ScrollMerchant) && layout.RepairButton.Contains(mouse))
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

    /// <summary>
    /// Gets how the Buy or Sell button is drawn: disabled with nothing staged, while the server's answer is pending, or
    /// when the cart costs more than <paramref name="balance"/>.
    /// </summary>
    internal static UiButtonState CommitState(in RectangleF button, int lines, bool isPending, bool isBuy, long total, long balance, Vector2? mouse, bool pointerDown) =>
        UiButton.Resolve(in button, mouse, pointerDown, lines > 0 && !isPending && (!isBuy || total <= balance));

    /// <summary>Pass 1: frames, rows, cells and buttons.</summary>
    private static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in TradeModalLayout layout,
        ReadOnlySpan<ItemSlot> slots,
        TraderView trader,
        TradeBasket basket,
        Vector2? mouse,
        bool pointerDown,
        long balance)
    {
        RectangleF window = new(layout.Ox, layout.Oy, PanelW, PanelH);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(layout.CloseButton, mouse, pointerDown));
        UiSurface.DrawCard(spriteBatch, skin, new RectangleF(layout.Ox + 16f, layout.Oy + 44f, 396f, TopCardH));
        UiSurface.DrawCard(spriteBatch, skin, new RectangleF(layout.Ox + 422f, layout.Oy + 44f, 322f, TopCardH));

        for (int i = 0; i < layout.VisibleStock; i++)
        {
            int idx = layout.ScrollOffset + i;
            RectangleF row = layout.StockRow(i);
            bool soldOut = trader.Remaining[idx] - basket.InCartAt(idx) <= 0;
            UiSurface.DrawSlot(spriteBatch, skin, in row, empty: false, hover: !soldOut && Hover(mouse, row));
        }

        if (layout.HasScrollbar)
        {
            DrawButton(spriteBatch, skin, layout.ScrollUpButton, UiButtonKind.Secondary, mouse, pointerDown);
            DrawButton(spriteBatch, skin, layout.ScrollDownButton, UiButtonKind.Secondary, mouse, pointerDown);
        }

        for (int s = 0; s < PlayerInventoryLayout.BagLimit; s++)
        {
            RectangleF cell = layout.BagCell(s);
            bool active = IsBagSlotActive(trader, basket, in slots[s], s);
            // A dimmed item hides the cell's fill, so it keeps the outline of an empty one.
            UiSurface.DrawSlot(spriteBatch, skin, in cell, empty: !active, hover: active && Hover(mouse, cell), basket.ReservedAt(s) > 0 ? s_reserved : default);
        }

        DrawCardSkin(spriteBatch, skin, layout.CartCard, basket.BuyLines.Count, basket.IsBuyPending, isBuy: true, basket.BuyTotal, balance, mouse, pointerDown);
        if (BuysFromPlayers(trader))
        {
            DrawCardSkin(spriteBatch, skin, layout.SellCard, basket.SellLines.Count, basket.IsSellPending, isBuy: false, basket.SellTotal, balance, mouse, pointerDown);
        }

        if (trader.CanRepair || trader.Kind == TraderKind.ScrollMerchant)
        {
            DrawButton(spriteBatch, skin, layout.RepairButton, UiButtonKind.Secondary, mouse, pointerDown);
            if (trader.CanRepair)
            {
                DrawButton(spriteBatch, skin, layout.EnhanceButton, UiButtonKind.Secondary, mouse, pointerDown);
            }
        }
    }

    private static void DrawButton(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, UiButtonKind kind, Vector2? mouse, bool pointerDown) =>
        UiButton.Draw(spriteBatch, skin, in bounds, kind, UiButton.Resolve(in bounds, mouse, pointerDown));

    private static void DrawCardSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF card, int lines, bool isPending, bool isBuy, long total, long balance, Vector2? mouse, bool pointerDown)
    {
        UiSurface.DrawCard(spriteBatch, skin, in card);
        for (int i = 0; lines == 0 && i < VisibleLines; i++)
        {
            RectangleF line = LineRect(card, i);
            UiSurface.DrawSlot(spriteBatch, skin, in line, empty: true, hover: false);
        }

        for (int i = 0; i < Math.Min(VisibleLines, lines); i++)
        {
            RectangleF line = LineRect(card, i);
            UiSurface.DrawSlot(spriteBatch, skin, in line, empty: false, hover: false);
            DrawButton(spriteBatch, skin, MinusRect(line), UiButtonKind.Secondary, mouse, pointerDown);
            DrawButton(spriteBatch, skin, PlusRect(line), UiButtonKind.Secondary, mouse, pointerDown);
        }

        RectangleF clear = ClearRect(card);
        UiButton.Draw(spriteBatch, skin, in clear, UiButtonKind.Secondary, UiButton.Resolve(in clear, mouse, pointerDown, lines > 0));
        RectangleF action = ActionRect(card);
        UiButton.Draw(spriteBatch, skin, in action, UiButtonKind.Primary, CommitState(in action, lines, isPending, isBuy, total, balance, mouse, pointerDown));
    }

    /// <summary>Pass 2: item icons, coins, the stock gauges, scrollbar and reserved markers.</summary>
    private static void DrawGeometry(
        GeometryBatch batch,
        in TradeModalLayout layout,
        ReadOnlySpan<ItemSlot> slots,
        TraderView trader,
        TradeBasket basket,
        IVectorArtLibrary? art)
    {
        UiWindowFrame.DrawCloseGlyph(batch, new RectangleF(layout.Ox, layout.Oy, PanelW, PanelH));
        CompiledItemVectorArt? coin = null;
        if (trader.UsesDiamonds)
        {
            _ = art?.TryGetUiIcon("diamond", out coin);
        }

        if (coin is null)
        {
            _ = art?.TryGetUiIcon("coin", out coin);
        }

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
            batch.FillRectangle(layout.ScrollThumb, UiPalette.BorderActive);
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
            VectorRigRenderer.DrawItemIcon(batch, coin, new Vector2(BalanceLeft(layout.CartCard) - 14f, layout.CartCard.Y + 14f), 16f);
        }
    }

    private static void DrawLineIcons(GeometryBatch batch, IVectorArtLibrary? art, RectangleF card, IReadOnlyList<TradeBasketLine> lines)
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

        long balance = trader.UsesDiamonds ? economy.LocalPlayerDiamonds : economy.LocalPlayerGold;
        BasketCardSpec buySpec = new(layout.CartCard, GameText.Get("trade_basket.cart"), basket.BuyLines, basket.BuyTotal, true, basket.BuyPricesChanged, basket.IsBuyPending, false);
        BasketCardSpec sellSpec = new(layout.SellCard, GameText.Get("trade_basket.to_sell"), basket.SellLines, basket.SellTotal, false, basket.SellPricesChanged, basket.IsSellPending, basket.SellNeedsEnhancedConfirm);
        ColorRgba currencyColor = trader.UsesDiamonds ? s_diamond : s_gold;
        DrawCardText(spriteBatch, font, inventory, in buySpec, balance, currencyColor);
        if (BuysFromPlayers(trader))
        {
            DrawCardText(spriteBatch, font, inventory, in sellSpec, balance, currencyColor);
        }

        DrawFooterText(spriteBatch, font, in layout, trader);

        Span<char> balanceBuf = stackalloc char[32];
        _ = balance.TryFormat(balanceBuf, out int balanceLen, "N0", CultureInfo.InvariantCulture);
        spriteBatch.DrawOutlinedString(font, balanceBuf[..balanceLen], new Vector2(BalanceLeft(layout.CartCard), layout.CartCard.Y + 7f), currencyColor, UiPalette.TextOutline, 1, Body);
    }

    private static void DrawHeaderText(SpriteBatch spriteBatch, BitmapFont font, in TradeModalLayout layout, TraderView trader)
    {
        ColorRgba black = UiPalette.TextOutline;
        UiWindowFrame.DrawTitle(spriteBatch, font, Title(trader.Kind), layout.Ox + 18f, layout.Oy, PanelW * 0.55f);
        int seconds = trader.SecondsUntilRestock(DateTimeOffset.UtcNow);
        string restock = s_restockLabel.Get(
            (seconds, GameText.Current.Version, !BuysFromPlayers(trader)),
            k => s_restockText.Format(k.Departs ? "trade.leaves_in" : "trade.restock_in", new TextArg("time", DurationTextFormatter.FormatClock(k.Seconds))));
        spriteBatch.DrawOutlinedString(font, restock, new Vector2(layout.Ox + PanelW - 48f - Width(font, restock, Body), layout.Oy + 13f), UiPalette.TextMuted, black, 1, Body);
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
        ColorRgba black = UiPalette.TextOutline;
        spriteBatch.DrawOutlinedString(font, GameText.Get("trade.stock"), new Vector2(layout.Ox + 26f, layout.Oy + 52f), UiPalette.TextMuted, black, 1, Body);

        Span<char> numBuf = stackalloc char[32];
        for (int i = 0; i < layout.VisibleStock; i++)
        {
            int idx = layout.ScrollOffset + i;
            RectangleF row = layout.StockRow(i);
            int left = trader.Remaining[idx] - basket.InCartAt(idx);
            bool soldOut = left <= 0;
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                font,
                inventory.Items.GetDisplayName(trader.ItemIds[idx]),
                new Vector2(row.X + 44f, row.Y + 7f),
                144f,
                soldOut ? UiPalette.TextMuted : UiPalette.TextPrimary,
                black,
                Body);
            string leftText = trader.Remaining[idx] == 0
                ? GameText.Get("trade.sold_out")
                : GameText.Format("trade.left", new TextArg("count", Math.Max(0, left)));
            spriteBatch.DrawOutlinedString(font, leftText, new Vector2(row.X + 192f, row.Y + 12f), soldOut ? s_soldOut : UiPalette.TextMuted, black, 1, Body);
            _ = trader.UnitPrices[idx].TryFormat(numBuf, out int priceLen, "N0", CultureInfo.InvariantCulture);
            long balance = trader.UsesDiamonds ? economy.LocalPlayerDiamonds : economy.LocalPlayerGold;
            ColorRgba priceColor = balance >= trader.UnitPrices[idx] ? (trader.UsesDiamonds ? s_diamond : s_gold) : UiPalette.DangerBorder;
            spriteBatch.DrawOutlinedString(
                font,
                numBuf[..priceLen],
                new Vector2(row.X + 270f, row.Y + 12f),
                priceColor,
                black,
                1,
                Body);
        }

        if (layout.HasScrollbar)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "^", layout.ScrollUpButton, UiPalette.TextPrimary, black, Body);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "v", layout.ScrollDownButton, UiPalette.TextPrimary, black, Body);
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
        ColorRgba black = UiPalette.TextOutline;
        spriteBatch.DrawOutlinedString(font, GameText.Get("trade.your_bag"), new Vector2(layout.Ox + 432f, layout.Oy + 52f), UiPalette.TextMuted, black, 1, Body);

        Span<char> numBuf = stackalloc char[32];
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
                _ = shown.TryFormat(numBuf, out int qtyLen, provider: CultureInfo.InvariantCulture);
                spriteBatch.DrawOutlinedString(font, numBuf[..qtyLen], new Vector2(cell.X + 3f, cell.Y + 2f), reserved > 0 ? s_reserved : UiPalette.TextPrimary, black, 1, Caption);
            }

            int amount = trader.SellPriceOf(slot.ItemId);
            if (amount > 0)
            {
                _ = amount.TryFormat(numBuf, out int priceLen, "N0", CultureInfo.InvariantCulture);
                ReadOnlySpan<char> price = numBuf[..priceLen];
                spriteBatch.DrawOutlinedString(font, price, new Vector2(cell.X + cell.Width - 4f - Width(font, price, Caption), cell.Y + cell.Height - 18f), s_gold, black, 1, Caption);
            }
        }
    }

    private static void DrawFooterText(SpriteBatch spriteBatch, BitmapFont font, in TradeModalLayout layout, TraderView trader)
    {
        if (trader.Kind == TraderKind.ScrollMerchant)
        {
            DrawLabel(spriteBatch, font, GameText.Get("skill_master.open_btn"), layout.RepairButton, UiPalette.TextPrimary);
        }
        else if (trader.CanRepair)
        {
            DrawLabel(spriteBatch, font, GameText.Get("trade.repair"), layout.RepairButton, UiPalette.TextPrimary);
            DrawLabel(spriteBatch, font, GameText.Get("trade.enhance"), layout.EnhanceButton, UiPalette.TextPrimary);
        }
    }

    private static float BalanceLeft(RectangleF cartCard) => cartCard.Right - 120f;

    private static void DrawLabel(SpriteBatch spriteBatch, BitmapFont font, string label, in RectangleF button, ColorRgba color) =>
        NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, label, in button, button.Width - 6f, color, UiPalette.TextOutline, Body);

    private static void DrawCardText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldInventoryView world,
        in BasketCardSpec spec,
        long gold,
        ColorRgba currencyColor)
    {
        ColorRgba black = UiPalette.TextOutline;
        RectangleF card = spec.Card;
        spriteBatch.DrawOutlinedString(font, spec.Title, new Vector2(card.X + 10f, card.Y + 7f), UiPalette.TextMuted, black, 1, Body);

        Span<char> numBuf = stackalloc char[32];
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
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                font,
                name,
                new Vector2(row.X + 26f, row.Y + 3f),
                nameMax,
                line.UpgradeLevel > 0 ? s_warning : UiPalette.TextPrimary,
                black,
                Body);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "-", minus, UiPalette.TextPrimary, black, Body);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "+", PlusRect(row), UiPalette.TextPrimary, black, Body);
            RectangleF qty = new(minus.Right, row.Y, PlusRect(row).X - minus.Right, row.Height);
            _ = line.Quantity.TryFormat(numBuf, out int qtyLen, provider: CultureInfo.InvariantCulture);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, numBuf[..qtyLen], qty, UiPalette.TextPrimary, black, Body);
            _ = line.Subtotal.TryFormat(numBuf, out int subLen, "N0", CultureInfo.InvariantCulture);
            ReadOnlySpan<char> subtotal = numBuf[..subLen];
            spriteBatch.DrawOutlinedString(font, subtotal, new Vector2(row.Right - 6f - Width(font, subtotal, Body), row.Y + 3f), currencyColor, black, 1, Body);
        }

        (string? status, ColorRgba color) = ResolveCardStatus(in spec, gold);
        float statusY = spec.Lines.Count == 0 ? card.Y + 32f : card.Y + 26f + (VisibleLines * LineStep) + 1f;
        if (status is not null)
        {
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, status, new Vector2(card.X + 10f, statusY), card.Width - 20f, color, black, Body);
        }

        RectangleF action = ActionRect(card);
        CachedText totalCache = spec.IsBuy ? s_buyTotalText : s_sellTotalText;
        CachedLabel<(long Total, int Version)> totalLabelCache = spec.IsBuy ? s_buyTotalLabel : s_sellTotalLabel;
        string totalText = totalLabelCache.Get(
            (spec.Total, GameText.Current.Version),
            k => totalCache.Format("trade_basket.total", new TextArg("gold", k.Total.ToString("N0", CultureInfo.InvariantCulture))));
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            totalText,
            new Vector2(card.X + 10f, action.Y + 5f),
            ClearRect(card).X - card.X - 16f,
            spec.IsBuy && spec.Total > gold ? UiPalette.DangerText : currencyColor,
            black,
            Body);
        DrawLabel(spriteBatch, font, GameText.Get("trade_basket.clear"), ClearRect(card), UiButton.TextColor(spec.Lines.Count > 0 ? UiButtonState.Normal : UiButtonState.Disabled));
        bool confirm = spec.PricesChanged || (!spec.IsBuy && spec.NeedsEnhancedConfirm);
        string label = GameText.Get(confirm ? "trade_basket.confirm" : spec.IsBuy ? "trade_basket.buy" : "trade_basket.sell");
        DrawLabel(spriteBatch, font, label, action, UiButton.TextColor(CommitState(in action, spec.Lines.Count, spec.IsPending, spec.IsBuy, spec.Total, gold, mouse: null, pointerDown: false)));
    }

    private static (string? Status, ColorRgba Color) ResolveCardStatus(in BasketCardSpec spec, long gold) =>
        spec.Lines.Count == 0
            ? (null, UiPalette.TextMuted) // The empty-slot outlines say where things go.
            : spec.IsPending ? (GameText.Get("trade_basket.waiting"), UiPalette.TextMuted)
            : spec.PricesChanged ? (GameText.Get("trade_basket.prices_changed"), s_warning)
            : !spec.IsBuy && spec.NeedsEnhancedConfirm ? (GameText.Get("trade_basket.enhanced_warning"), s_warning)
            : spec.IsBuy && spec.Total > gold ? (GameText.Get("trade_basket.not_enough_gold"), UiPalette.DangerBorder)
            : spec.Lines.Count > VisibleLines ? ((spec.IsBuy ? s_buyMoreText : s_sellMoreText).Format("trade_basket.more", new TextArg("count", spec.Lines.Count - VisibleLines)), UiPalette.TextMuted)
            : (null, UiPalette.TextMuted);

    private static bool IsBagSlotActive(TraderView trader, TradeBasket basket, in ItemSlot slot, int bagSlot) =>
        !slot.IsEmpty && trader.SellPriceOf(slot.ItemId) > 0 && slot.Quantity > basket.ReservedAt(bagSlot);

    /// <summary>Gets whether the window has a sell side.</summary>
    internal static bool BuysFromPlayers(TraderView trader) => trader.Kind != TraderKind.None;

    /// <summary>Gets the window title of a trader kind.</summary>
    public static string Title(TraderKind kind) => kind switch
    {
        TraderKind.Merchant => GameText.Get("trade.title_merchant"),
        TraderKind.Blacksmith => GameText.Get("trade.title_blacksmith"),
        TraderKind.OreBroker => GameText.Get("trade.title_ore_broker"),
        TraderKind.Provisioner => GameText.Get("trade.title_provisioner"),
        TraderKind.ScrollMerchant => GameText.Get("trade.title_scroll_merchant"),
        // Only the wandering trader has no kind of its own (ADR-089 D5: it sells and never buys).
        TraderKind.None => GameText.Get("trade.title_wanderer"),
        TraderKind.General or _ => GameText.Get("trade.title_general"),
    };

    private static bool Hover(Vector2? mouse, RectangleF rect) => mouse.HasValue && rect.Contains(mouse.Value);

    private static float Width(BitmapFont font, ReadOnlySpan<char> text, float scale) =>
        font.MeasureString(text, TextLayoutOptions.Default, scale).Width;
}
