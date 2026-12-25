// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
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
using Carbon.Items.Definitions;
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
public sealed class TradeModalWidget
{
    /// <summary>Basket or cart lines shown at once; arrows scroll to the rest.</summary>
    public const int VisibleLines = 3;

    private const float TopCardH = 404f;
    private const float Body = UiMetrics.BodyScale;
    private const float Caption = UiMetrics.CaptionScale;

    private readonly CachedLabel<(int Seconds, int Version, bool Departs)> _restockLabel = new();
    private readonly CachedLabel<(long Total, int Version)> _buyTotalLabel = new();
    private readonly CachedLabel<(long Total, int Version)> _sellTotalLabel = new();
    private readonly CachedLabel<(int Left, int Version)>[] _stockLeftLabels = CachedLabel<(int Left, int Version)>.Rows(MaxStockRows);
    private readonly CachedLabel<(string Name, int Level, int Version)>[] _buyNames = CachedLabel<(string Name, int Level, int Version)>.Rows(VisibleLines);
    private readonly CachedLabel<(string Name, int Level, int Version)>[] _sellNames = CachedLabel<(string Name, int Level, int Version)>.Rows(VisibleLines);

    private readonly record struct BasketCardSpec(
        RectangleF Card,
        string Title,
        IReadOnlyList<TradeBasketLine> Lines,
        int Scroll,
        long Total,
        bool IsBuy,
        bool PricesChanged,
        bool IsPending,
        bool NeedsEnhancedConfirm,
        bool NeedsFavoriteConfirm);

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

        if (TryHitTestHeader(mouse, trader, basket, in layout, out TradeWindowHit headerHit))
        {
            return headerHit;
        }

        if (TryHitTestCard(mouse, layout.CartCard, basket.BuyLines, basket.BuyScroll, TradeWindowTarget.BuyButton, TradeWindowTarget.ClearBuy, TradeWindowTarget.BuyMinus, TradeWindowTarget.BuyPlus, out TradeWindowHit cartHit))
        {
            return cartHit;
        }

        if (BuysFromPlayers(trader) && TryHitTestCard(mouse, layout.SellCard, basket.SellLines, basket.SellScroll, TradeWindowTarget.SellButton, TradeWindowTarget.ClearSell, TradeWindowTarget.SellMinus, TradeWindowTarget.SellPlus, out TradeWindowHit sellHit))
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
    /// Finds the item under <paramref name="mouse"/>: a stock row (as the piece a purchase gives) or an occupied bag cell.
    /// </summary>
    internal static bool TryGetHovered(
        Vector2 mouse, TraderView trader, IWorldReadModel world, int viewportWidth, int viewportHeight, int stockScrollOffset,
        out ItemSlot item, out RectangleF anchor, out int bagSlot)
    {
        bagSlot = -1;
        TradeModalLayout layout = BuildLayout(viewportWidth, viewportHeight, trader.ItemIds.Length, stockScrollOffset);
        for (int i = 0; i < layout.VisibleStock; i++)
        {
            anchor = layout.StockRow(i);
            if (anchor.Contains(mouse))
            {
                uint id = trader.ItemIds[layout.ScrollOffset + i];
                float durability = world.Items.Rules.Items.TryGet(id, out ItemArchetype? def) && def is not null ? def.MaxDurability : 0f;
                item = new ItemSlot(id, 1, Durability: durability);
                return true;
            }
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        for (int s = 0; s < PlayerInventoryLayout.BagLimit; s++)
        {
            anchor = layout.BagCell(s);
            if (!slots[s].IsEmpty && anchor.Contains(mouse))
            {
                item = slots[s];
                bagSlot = s;
                return true;
            }
        }

        item = ItemSlot.Empty;
        anchor = default;
        return false;
    }

    /// <summary>
    /// Draws the window over a dimmed screen, in three passes (skin, geometry, text), then the item being dragged
    /// (<paramref name="draggedSlot"/>, a bag slot, or -1) under the cursor.
    /// </summary>
    public void Render(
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
        bool pointerDown = false,
        float time = 0f,
        GraphicsQuality quality = GraphicsQuality.High)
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
        UiWindowFrame.DrawScrim(geometryBatch, viewportWidth, viewportHeight, backdropFade);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        long balance = trader.UsesDiamonds ? economy.LocalPlayerDiamonds : economy.LocalPlayerGold;
        DrawSkin(spriteBatch, skin, inventory, in layout, slots, trader, basket, mouse, pointerDown, balance);
        spriteBatch.End();

        geometryBatch.Begin(screenProj);
        DrawGeometry(geometryBatch, inventory, in layout, slots, trader, basket, art, balance, time, quality);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawText(spriteBatch, font, in layout, slots, inventory, economy, trader, basket, mouse, pointerDown);
        spriteBatch.End();

        if (mouse.HasValue && (uint)draggedSlot < PlayerInventoryLayout.BagLimit && !slots[draggedSlot].IsEmpty)
        {
            geometryBatch.Begin(screenProj);
            DragGhost.DrawIcon(geometryBatch, art, ItemCellState.Of(inventory.Items.Rules, in slots[draggedSlot]), mouse.Value, time, quality);
            geometryBatch.End();
            spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
            DragGhost.DrawText(spriteBatch, font, slots[draggedSlot].Quantity, mouse.Value);
            spriteBatch.End();
        }
    }

    private static bool TryHitTestFooter(Vector2 mouse, TraderView trader, in TradeModalLayout layout, out TradeWindowHit hit)
    {
        if (ShowsRepair(trader) && layout.RepairButton.Contains(mouse))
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

    // The card headers: the arrows of a long list, and the basket's "raw materials" button.
    private static bool TryHitTestHeader(Vector2 mouse, TraderView trader, TradeBasket basket, in TradeModalLayout layout, out TradeWindowHit hit)
    {
        bool sells = BuysFromPlayers(trader);
        hit = basket.BuyLines.Count > VisibleLines && LinesUpRect(layout.CartCard, isBuy: true).Contains(mouse) ? new TradeWindowHit(TradeWindowTarget.BuyScrollUp)
            : basket.BuyLines.Count > VisibleLines && LinesDownRect(layout.CartCard, isBuy: true).Contains(mouse) ? new TradeWindowHit(TradeWindowTarget.BuyScrollDown)
            : sells && basket.SellLines.Count > VisibleLines && LinesUpRect(layout.SellCard, isBuy: false).Contains(mouse) ? new TradeWindowHit(TradeWindowTarget.SellScrollUp)
            : sells && basket.SellLines.Count > VisibleLines && LinesDownRect(layout.SellCard, isBuy: false).Contains(mouse) ? new TradeWindowHit(TradeWindowTarget.SellScrollDown)
            : sells && MaterialsRect(layout.SellCard).Contains(mouse) ? new TradeWindowHit(TradeWindowTarget.SellMaterials)
            : TradeWindowHit.None;
        return hit.Target != TradeWindowTarget.None;
    }

    private static bool TryHitTestCard(
        Vector2 mouse,
        RectangleF card,
        IReadOnlyList<TradeBasketLine> lines,
        int storedScroll,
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

        int scroll = LineScroll(storedScroll, lines.Count, VisibleLines);
        for (int i = 0; i < Math.Min(VisibleLines, lines.Count); i++)
        {
            RectangleF line = LineRect(card, i);
            if (MinusRect(line).Contains(mouse))
            {
                hit = new TradeWindowHit(minusTarget, scroll + i);
                return true;
            }

            if (PlusRect(line).Contains(mouse))
            {
                hit = new TradeWindowHit(plusTarget, scroll + i);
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
        UiButton.Resolve(in button, mouse, pointerDown, CanCommit(lines, isPending, isBuy, total, balance));

    // What the window shows and enables: drawing, hit-testing and keyboard focus ask the same questions.
    internal static bool ShowsRepair(TraderView trader) => trader.CanRepair || trader.Kind == TraderKind.ScrollMerchant;

    internal static bool IsSoldOut(TraderView trader, TradeBasket basket, int stockIndex) => trader.Remaining[stockIndex] - basket.InCartAt(stockIndex) <= 0;

    internal static bool IsBagSlotActive(TraderView trader, TradeBasket basket, in ItemSlot slot, int bagSlot) =>
        !slot.IsEmpty && trader.SellPriceOf(slot.ItemId) > 0 && slot.Quantity > basket.ReservedAt(bagSlot);

    internal static bool CanClear(int lines) => lines > 0;

    internal static bool CanAddMaterials(TradeBasket basket) => !basket.IsSellPending;

    internal static bool CanCommit(int lines, bool isPending, bool isBuy, long total, long balance) =>
        lines > 0 && !isPending && (!isBuy || total <= balance);

    /// <summary>Pass 1: frames, rows, cells and buttons.</summary>
    private static void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldInventoryView inventory,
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
            bool soldOut = IsSoldOut(trader, basket, idx);
            UiRow.Draw(spriteBatch, skin, in row, !soldOut && Hover(mouse, row));
        }

        if (layout.HasScrollbar)
        {
            DrawArrow(spriteBatch, skin, layout.ScrollUpButton, UiPixelGlyph.ArrowUp, mouse, pointerDown);
            DrawArrow(spriteBatch, skin, layout.ScrollDownButton, UiPixelGlyph.ArrowDown, mouse, pointerDown);
        }

        for (int s = 0; s < PlayerInventoryLayout.BagLimit; s++)
        {
            RectangleF cell = layout.BagCell(s);
            bool active = IsBagSlotActive(trader, basket, in slots[s], s);
            ItemCell.Draw(spriteBatch, skin, in cell, BagCell(inventory, trader, basket, in slots[s], s) with { Hover = active && Hover(mouse, cell) });
        }

        DrawCardSkin(spriteBatch, skin, layout.CartCard, basket.BuyLines.Count, basket.IsBuyPending, isBuy: true, basket.BuyTotal, balance, mouse, pointerDown);
        if (BuysFromPlayers(trader))
        {
            DrawCardSkin(spriteBatch, skin, layout.SellCard, basket.SellLines.Count, basket.IsSellPending, isBuy: false, basket.SellTotal, balance, mouse, pointerDown);
            RectangleF materials = MaterialsRect(layout.SellCard);
            UiButton.Draw(spriteBatch, skin, in materials, UiButtonKind.Secondary, UiButton.Resolve(in materials, mouse, pointerDown, CanAddMaterials(basket)));
        }

        if (ShowsRepair(trader))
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

    private static void DrawArrow(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, UiPixelGlyph glyph, Vector2? mouse, bool pointerDown)
    {
        UiButtonState state = UiButton.Resolve(in bounds, mouse, pointerDown);
        UiButton.Draw(spriteBatch, skin, in bounds, UiButtonKind.Secondary, state);
        UiPixelGlyphs.DrawIn(spriteBatch, skin, glyph, UiButton.LabelRect(in bounds, state), UiButton.TextColor(state));
    }

    // What the trader does not take is dimmed; what is in the basket is marked set aside.
    private static ItemCellState BagCell(IWorldInventoryView inventory, TraderView trader, TradeBasket basket, in ItemSlot slot, int index) =>
        ItemCellState.Of(inventory.Items.Rules, in slot) with
        {
            Refused = !slot.IsEmpty && !IsBagSlotActive(trader, basket, in slot, index),
            SetAside = basket.ReservedAt(index) > 0,
        };

    private static void DrawCardSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF card, int lines, bool isPending, bool isBuy, long total, long balance, Vector2? mouse, bool pointerDown)
    {
        UiSurface.DrawCard(spriteBatch, skin, in card);
        for (int i = 0; lines == 0 && i < VisibleLines; i++)
        {
            RectangleF line = LineRect(card, i);
            UiRow.Draw(spriteBatch, skin, in line, hover: false);
        }

        for (int i = 0; i < Math.Min(VisibleLines, lines); i++)
        {
            RectangleF line = LineRect(card, i);
            UiRow.Draw(spriteBatch, skin, in line, hover: false);
            DrawButton(spriteBatch, skin, MinusRect(line), UiButtonKind.Secondary, mouse, pointerDown);
            DrawButton(spriteBatch, skin, PlusRect(line), UiButtonKind.Secondary, mouse, pointerDown);
        }

        if (lines > VisibleLines)
        {
            DrawArrow(spriteBatch, skin, LinesUpRect(card, isBuy), UiPixelGlyph.ArrowUp, mouse, pointerDown);
            DrawArrow(spriteBatch, skin, LinesDownRect(card, isBuy), UiPixelGlyph.ArrowDown, mouse, pointerDown);
        }

        RectangleF clear = ClearRect(card);
        UiButton.Draw(spriteBatch, skin, in clear, UiButtonKind.Secondary, UiButton.Resolve(in clear, mouse, pointerDown, CanClear(lines)));
        RectangleF action = ActionRect(card);
        UiButton.Draw(spriteBatch, skin, in action, UiButtonKind.Primary, CommitState(in action, lines, isPending, isBuy, total, balance, mouse, pointerDown));
    }

    /// <summary>Pass 2: item icons, coins, the stock gauges, scrollbar and reserved markers.</summary>
    private static void DrawGeometry(
        GeometryBatch batch,
        IWorldInventoryView inventory,
        in TradeModalLayout layout,
        ReadOnlySpan<ItemSlot> slots,
        TraderView trader,
        TradeBasket basket,
        IVectorArtLibrary? art,
        long balance,
        float time,
        GraphicsQuality quality)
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

            if (balance < trader.UnitPrices[idx])
            {
                UiGlyphs.DrawLacking(batch, LackingBox(row));
            }

            int left = Math.Max(0, trader.Remaining[idx] - basket.InCartAt(idx));
            float frac = trader.Stocked[idx] == 0 ? 0f : left / (float)trader.Stocked[idx];
            RectangleF gauge = new(row.X + 44f, row.Y + row.Height - 6f, 144f, 3f);
            batch.FillRectangle(gauge, UiPalette.GaugeTrack);
            batch.FillRectangle(new RectangleF(gauge.X, gauge.Y, gauge.Width * frac, gauge.Height), left == 0 ? UiPalette.DangerText : UiPalette.GaugeFill);
            if (basket.InCartAt(idx) > 0)
            {
                batch.FillRectangle(new RectangleF(row.X, row.Y + 4f, 3f, row.Height - 8f), UiPalette.ReservedMark);
            }
        }

        if (layout.HasScrollbar)
        {
            batch.FillRectangle(layout.ScrollTrack, UiPalette.GaugeTrack);
            batch.FillRectangle(layout.ScrollThumb, UiPalette.BorderActive);
        }

        for (int s = 0; s < PlayerInventoryLayout.BagLimit; s++)
        {
            ItemCell.DrawIcon(batch, art, layout.BagCell(s), BagCell(inventory, trader, basket, in slots[s], s), time, quality, iconScale: 0.75f);
        }

        DrawLineIcons(batch, art, layout.CartCard, basket.BuyLines, basket.BuyScroll);
        DrawLineIcons(batch, art, layout.SellCard, basket.SellLines, basket.SellScroll);
        if (coin is not null)
        {
            VectorRigRenderer.DrawItemIcon(batch, coin, new Vector2(BalanceLeft(layout.CartCard) - 14f, layout.CartCard.Y + 14f), 16f);
        }
    }

    private static void DrawLineIcons(GeometryBatch batch, IVectorArtLibrary? art, RectangleF card, IReadOnlyList<TradeBasketLine> lines, int storedScroll)
    {
        int scroll = LineScroll(storedScroll, lines.Count, VisibleLines);
        for (int i = 0; i < Math.Min(VisibleLines, lines.Count); i++)
        {
            RectangleF line = LineRect(card, i);
            if (art is not null && art.TryGetItem(lines[scroll + i].ItemId, out CompiledItemVectorArt? icon))
            {
                VectorRigRenderer.DrawItemIcon(batch, icon, new Vector2(line.X + 12f, line.Y + (line.Height * 0.5f)), 18f);
            }
        }
    }

    /// <summary>Pass 3: labels.</summary>
    private void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in TradeModalLayout layout,
        ReadOnlySpan<ItemSlot> slots,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        TraderView trader,
        TradeBasket basket,
        Vector2? mouse,
        bool pointerDown)
    {
        this.DrawHeaderText(spriteBatch, font, in layout, trader);
        this.DrawStockText(spriteBatch, font, in layout, inventory, economy, trader, basket, mouse, pointerDown);
        DrawBagText(spriteBatch, font, in layout, slots, trader, basket);

        long balance = trader.UsesDiamonds ? economy.LocalPlayerDiamonds : economy.LocalPlayerGold;
        BasketCardSpec buySpec = new(layout.CartCard, GameText.Get("trade_basket.cart"), basket.BuyLines, basket.BuyScroll, basket.BuyTotal, true, basket.BuyPricesChanged, basket.IsBuyPending, false, false);
        BasketCardSpec sellSpec = new(layout.SellCard, GameText.Get("trade_basket.to_sell"), basket.SellLines, basket.SellScroll, basket.SellTotal, false, basket.SellPricesChanged, basket.IsSellPending, basket.SellNeedsEnhancedConfirm, basket.SellNeedsFavoriteConfirm);
        ColorRgba currencyColor = trader.UsesDiamonds ? UiPalette.DiamondText : UiPalette.GoldText;
        this.DrawCardText(spriteBatch, font, inventory, in buySpec, balance, currencyColor, mouse, pointerDown);
        if (BuysFromPlayers(trader))
        {
            this.DrawCardText(spriteBatch, font, inventory, in sellSpec, balance, currencyColor, mouse, pointerDown);
            RectangleF materials = MaterialsRect(layout.SellCard);
            UiButton.DrawLabel(
                spriteBatch, font, GameText.Get("trade_basket.add_materials"), in materials, UiButton.Resolve(in materials, mouse, pointerDown, CanAddMaterials(basket)));
        }

        DrawFooterText(spriteBatch, font, in layout, trader, mouse, pointerDown);

        Span<char> balanceBuf = stackalloc char[32];
        _ = balance.TryFormat(balanceBuf, out int balanceLen, "N0", CultureInfo.InvariantCulture);
        Put(spriteBatch, font, balanceBuf[..balanceLen], new Vector2(BalanceLeft(layout.CartCard), layout.CartCard.Y + 7f), layout.CartCard.Right - BalanceLeft(layout.CartCard) - 6f, currencyColor);
    }

    private void DrawHeaderText(SpriteBatch spriteBatch, BitmapFont font, in TradeModalLayout layout, TraderView trader)
    {
        UiWindowFrame.DrawTitle(spriteBatch, font, Title(trader.Kind), layout.Ox + 18f, layout.Oy, PanelW * 0.55f);
        int seconds = trader.SecondsUntilRestock(DateTimeOffset.UtcNow);
        string restock = _restockLabel.Get(
            (seconds, GameText.Current.Version, !BuysFromPlayers(trader)),
            static k => GameText.Format(k.Departs ? "trade.leaves_in" : "trade.restock_in", new TextArg("time", DurationTextFormatter.FormatClock(k.Seconds))));
        PutRight(spriteBatch, font, restock, layout.Ox + PanelW - 48f, layout.Oy + 13f, PanelW * 0.35f, UiPalette.TextMuted);
    }

    private void DrawStockText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in TradeModalLayout layout,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        TraderView trader,
        TradeBasket basket,
        Vector2? mouse,
        bool pointerDown)
    {
        ColorRgba black = UiPalette.TextOutline;
        Put(spriteBatch, font, GameText.Get("trade.stock"), new Vector2(layout.Ox + 26f, layout.Oy + 52f), 360f, UiPalette.TextMuted);

        Span<char> numBuf = stackalloc char[32];
        for (int i = 0; i < layout.VisibleStock; i++)
        {
            int idx = layout.ScrollOffset + i;
            RectangleF row = layout.StockRow(i);
            int left = trader.Remaining[idx] - basket.InCartAt(idx);
            bool soldOut = IsSoldOut(trader, basket, idx);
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
                : _stockLeftLabels[i].Get(
                    (Math.Max(0, left), GameText.Current.Version),
                    static k => GameText.Format("trade.left", new TextArg("count", k.Left)));
            Put(spriteBatch, font, leftText, new Vector2(row.X + 192f, row.Y + 12f), 58f, soldOut ? UiPalette.DangerText : UiPalette.TextMuted);
            _ = trader.UnitPrices[idx].TryFormat(numBuf, out int priceLen, "N0", CultureInfo.InvariantCulture);
            long balance = trader.UsesDiamonds ? economy.LocalPlayerDiamonds : economy.LocalPlayerGold;
            ColorRgba priceColor = balance >= trader.UnitPrices[idx] ? (trader.UsesDiamonds ? UiPalette.DiamondText : UiPalette.GoldText) : UiPalette.DangerText;
            Put(spriteBatch, font, numBuf[..priceLen], new Vector2(row.X + 270f, row.Y + 12f), LackingBox(row).X - row.X - 274f, priceColor);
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
        Put(spriteBatch, font, GameText.Get("trade.your_bag"), new Vector2(layout.Ox + 432f, layout.Oy + 52f), 300f, UiPalette.TextMuted);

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
                Put(spriteBatch, font, numBuf[..qtyLen], new Vector2(cell.X + 3f, cell.Y + 2f), cell.Width - 6f, reserved > 0 ? UiPalette.ReservedMark : UiPalette.TextPrimary, Caption);
            }

            int amount = trader.SellPriceOf(slot.ItemId);
            if (amount > 0)
            {
                _ = amount.TryFormat(numBuf, out int priceLen, "N0", CultureInfo.InvariantCulture);
                PutRight(spriteBatch, font, numBuf[..priceLen], cell.Right - 4f, cell.Bottom - 22f, cell.Width - 6f, UiPalette.GoldText, Caption);
            }
        }
    }

    private static void DrawFooterText(SpriteBatch spriteBatch, BitmapFont font, in TradeModalLayout layout, TraderView trader, Vector2? mouse, bool pointerDown)
    {
        RectangleF repair = layout.RepairButton;
        if (trader.Kind == TraderKind.ScrollMerchant)
        {
            UiButton.DrawLabel(spriteBatch, font, GameText.Get("skill_master.open_btn"), in repair, UiButton.Resolve(in repair, mouse, pointerDown));
        }
        else if (trader.CanRepair)
        {
            RectangleF enhance = layout.EnhanceButton;
            UiButton.DrawLabel(spriteBatch, font, GameText.Get("trade.repair"), in repair, UiButton.Resolve(in repair, mouse, pointerDown));
            UiButton.DrawLabel(spriteBatch, font, GameText.Get("trade.enhance"), in enhance, UiButton.Resolve(in enhance, mouse, pointerDown));
        }
    }

    private static float BalanceLeft(RectangleF cartCard) => cartCard.Right - 120f;

    private static RectangleF LackingBox(RectangleF row) => new(row.Right - 18f, row.Y + ((row.Height - 12f) * 0.5f), 12f, 12f);

    private static void Put(SpriteBatch spriteBatch, BitmapFont font, ReadOnlySpan<char> text, Vector2 at, float width, ColorRgba color, float scale = Body) =>
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, text, at, width, color, UiPalette.TextOutline, scale);

    private static void PutRight(SpriteBatch spriteBatch, BitmapFont font, ReadOnlySpan<char> text, float right, float y, float width, ColorRgba color, float scale = Body) =>
        Put(spriteBatch, font, text, new Vector2(right - MathF.Min(width, Width(font, text, scale)), y), width, color, scale);

    private void DrawCardText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldInventoryView world,
        in BasketCardSpec spec,
        long gold,
        ColorRgba currencyColor,
        Vector2? mouse,
        bool pointerDown)
    {
        ColorRgba black = UiPalette.TextOutline;
        RectangleF card = spec.Card;
        Put(spriteBatch, font, spec.Title, new Vector2(card.X + 10f, card.Y + 7f), spec.Lines.Count > VisibleLines ? 70f : 130f, UiPalette.TextMuted);

        Span<char> numBuf = stackalloc char[32];
        int scroll = LineScroll(spec.Scroll, spec.Lines.Count, VisibleLines);
        if (spec.Lines.Count > VisibleLines)
        {
            RectangleF up = LinesUpRect(card, spec.IsBuy);
            RectangleF down = LinesDownRect(card, spec.IsBuy);
            _ = numBuf.TryWrite(CultureInfo.InvariantCulture, $"{scroll + 1}-{scroll + VisibleLines}/{spec.Lines.Count}", out int rangeLen);
            PutRight(spriteBatch, font, numBuf[..rangeLen], up.X - 4f, card.Y + 7f, 70f, UiPalette.TextMuted);
        }

        for (int i = 0; i < Math.Min(VisibleLines, spec.Lines.Count); i++)
        {
            TradeBasketLine line = spec.Lines[scroll + i];
            RectangleF row = LineRect(card, i);
            RectangleF minus = MinusRect(row);
            string name = world.Items.GetDisplayName(line.ItemId);
            if (line.UpgradeLevel > 0)
            {
                name = (spec.IsBuy ? _buyNames : _sellNames)[i].Get(
                    (name, line.UpgradeLevel, GameText.Current.Version),
                    static k => GameText.Format("trade_basket.enhanced_name", new TextArg("name", k.Name), new TextArg("level", k.Level)));
            }

            float nameMax = minus.X - (row.X + 26f) - 6f;
            NineSliceUiSkin.DrawTruncatedOutlinedString(
                spriteBatch,
                font,
                name,
                new Vector2(row.X + 26f, row.Y + 3f),
                nameMax,
                line.IsEnhanced ? UiPalette.TextWarm : UiPalette.TextPrimary,
                black,
                Body);
            RectangleF plus = PlusRect(row);
            UiButton.DrawLabel(spriteBatch, font, "-", in minus, UiButton.Resolve(in minus, mouse, pointerDown));
            UiButton.DrawLabel(spriteBatch, font, "+", in plus, UiButton.Resolve(in plus, mouse, pointerDown));
            RectangleF qty = new(minus.Right, row.Y, plus.X - minus.Right, row.Height);
            _ = line.Quantity.TryFormat(numBuf, out int qtyLen, provider: CultureInfo.InvariantCulture);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, numBuf[..qtyLen], qty, UiPalette.TextPrimary, black, Body);
            _ = line.Subtotal.TryFormat(numBuf, out int subLen, "N0", CultureInfo.InvariantCulture);
            PutRight(spriteBatch, font, numBuf[..subLen], row.Right - 6f, row.Y + 3f, row.Right - plus.Right - 10f, currencyColor);
        }

        (string? status, ColorRgba color) = ResolveCardStatus(in spec, gold);
        float statusY = spec.Lines.Count == 0 ? card.Y + 32f : card.Y + 26f + (VisibleLines * LineStep) + 1f;
        if (status is not null)
        {
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, status, new Vector2(card.X + 10f, statusY), card.Width - 20f, color, black, Body);
        }

        RectangleF action = ActionRect(card);
        string totalText = (spec.IsBuy ? _buyTotalLabel : _sellTotalLabel).Get(
            (spec.Total, GameText.Current.Version),
            static k => GameText.Format("trade_basket.total", new TextArg("gold", k.Total.ToString("N0", CultureInfo.InvariantCulture))));
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            totalText,
            new Vector2(card.X + 10f, action.Y + 5f),
            ClearRect(card).X - card.X - 16f,
            spec.IsBuy && spec.Total > gold ? UiPalette.DangerText : currencyColor,
            black,
            Body);
        RectangleF clear = ClearRect(card);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("trade_basket.clear"), in clear, UiButton.Resolve(in clear, mouse, pointerDown, CanClear(spec.Lines.Count)));
        bool confirm = spec.PricesChanged || (!spec.IsBuy && (spec.NeedsEnhancedConfirm || spec.NeedsFavoriteConfirm));
        string label = GameText.Get(confirm ? "trade_basket.confirm" : spec.IsBuy ? "trade_basket.buy" : "trade_basket.sell");
        UiButton.DrawLabel(spriteBatch, font, label, in action, CommitState(in action, spec.Lines.Count, spec.IsPending, spec.IsBuy, spec.Total, gold, mouse, pointerDown));
    }

    private static (string? Status, ColorRgba Color) ResolveCardStatus(in BasketCardSpec spec, long gold) =>
        spec.Lines.Count == 0
            ? (null, UiPalette.TextMuted) // The empty-slot outlines say where things go.
            : spec.IsPending ? (GameText.Get("trade_basket.waiting"), UiPalette.TextMuted)
            : spec.PricesChanged ? (GameText.Get("trade_basket.prices_changed"), UiPalette.TextWarm)
            : !spec.IsBuy && spec.NeedsFavoriteConfirm ? (GameText.Get("trade_basket.favorite_warning"), UiPalette.TextWarm)
            : !spec.IsBuy && spec.NeedsEnhancedConfirm ? (GameText.Get("trade_basket.enhanced_warning"), UiPalette.TextWarm)
            : spec.IsBuy && spec.Total > gold ? (GameText.Get("trade_basket.not_enough_gold"), UiPalette.DangerText)
            : (null, UiPalette.TextMuted);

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
