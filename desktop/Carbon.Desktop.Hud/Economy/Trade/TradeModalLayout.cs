// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Trade;

/// <summary>
/// Where everything of the trader window is (ADR-025), shared by drawing, clicking and focus: the goods on the left; on the
/// right the bag and under it the card of what is to be sold. Each side ends in a line that says what it costs or fetches
/// and holds its Clear and Buy or Sell.
/// </summary>
internal readonly record struct TradeModalLayout(Vector2 Origin, int Stock, int FirstStock, int SaleLines, int FirstSale)
{
    public const float Width = 816f;
    public const float Height = 532f;

    /// <summary>Goods shown at once before the list scrolls.</summary>
    public const int MaxStockRows = 8;

    /// <summary>Chosen stacks shown at once before the sale list scrolls.</summary>
    public const int MaxSaleRows = 5;

    private const float GoodsWidth = 324f;
    private const float SaleHeight = 220f;
    private const float CardInset = UiMetrics.CardInset;
    private const float ScrollGutter = 14f;
    private const float FootHeight = 26f;

    // Under a row of buttons, to the edge of its card.
    private const float FootInset = 10f;
    private const float FootGap = 4f;
    private const float SaleFootGap = 2f;
    private const float StatusHeight = 16f;
    private const float ClearWidth = 64f;
    private const float ActionWidth = 96f;
    private const float StepperWidth = 64f;
    private const float SumWidth = 84f;
    private const float HeaderButtonWidth = 96f;
    private const float WalletWidth = 190f;

    public int StockRows => Math.Min(MaxStockRows, this.Stock - this.FirstStock);

    public int SaleRows => Math.Min(MaxSaleRows, this.SaleLines - this.FirstSale);

    public RectangleF Window => new(this.Origin.X, this.Origin.Y, Width, Height);

    public RectangleF Close => UiWindowFrame.CloseRect(this.Window);

    public RectangleF Goods => new(
        this.Origin.X + UiMetrics.WindowInset, this.Origin.Y + UiMetrics.WindowContentTop, GoodsWidth,
        Height - UiMetrics.WindowContentTop - UiMetrics.WindowInset);

    public BagPane Bag => new(new Vector2(this.Goods.Right + UiMetrics.WindowCardGap, this.Goods.Y), ItemCellSize.Medium);

    public RectangleF Sale
    {
        get
        {
            RectangleF bag = this.Bag.Card;
            return new RectangleF(bag.X, bag.Bottom + UiMetrics.WindowCardGap, bag.Width, SaleHeight);
        }
    }

    public RectangleF GoodsCaption => new(this.Goods.X + CardInset, this.Goods.Y + CardInset, GoodsWidth - (2f * CardInset), CaptionLine.Height);

    public RectangleF GoodsStatus => new(this.Goods.X + CardInset, this.Goods.Bottom - FootInset - FootHeight - FootGap - StatusHeight, this.GoodsCaption.Width, StatusHeight);

    public RectangleF Buy => new(this.Goods.Right - CardInset - ActionWidth, this.GoodsStatus.Bottom + FootGap, ActionWidth, FootHeight);

    public RectangleF ClearBuy => new(this.Buy.X - UiMetrics.Space2 - ClearWidth, this.Buy.Y, ClearWidth, FootHeight);

    public RectangleF BuyTotal => new(this.GoodsCaption.X, this.Buy.Y, this.ClearBuy.X - UiMetrics.Space2 - this.GoodsCaption.X, FootHeight);

    public RectangleF SaleCaption => new(this.Sale.X + CardInset, this.Sale.Y + CardInset, this.Sale.Width - (2f * CardInset), CaptionLine.Height);

    public RectangleF Materials => new(this.SaleCaption.Right - 130f, this.SaleCaption.Y, 130f, UiChip.Height - 2f);

    public RectangleF SaleStatus => new(this.SaleCaption.X, this.Sale.Bottom - FootInset - FootHeight - SaleFootGap - StatusHeight, this.SaleCaption.Width, StatusHeight);

    public RectangleF Sell => new(this.Sale.Right - CardInset - ActionWidth, this.SaleStatus.Bottom + SaleFootGap, ActionWidth, FootHeight);

    public RectangleF ClearSale => new(this.Sell.X - UiMetrics.Space2 - ClearWidth, this.Sell.Y, ClearWidth, FootHeight);

    public RectangleF SellTotal => new(this.SaleCaption.X, this.Sell.Y, this.ClearSale.X - UiMetrics.Space2 - this.SaleCaption.X, FootHeight);

    public RectangleF Enhance => new(this.Close.X - UiMetrics.Space2 - HeaderButtonWidth, this.Origin.Y + 6f, HeaderButtonWidth, FootHeight);

    /// <summary>Gets the blacksmith's Repair, or the scroll merchant's skills: the header button left of Enhance.</summary>
    public RectangleF Repair(bool withEnhance) =>
        withEnhance ? this.Enhance with { X = this.Enhance.X - UiMetrics.Space2 - HeaderButtonWidth } : this.Enhance;

    /// <summary>Gets where "You have" and the purse end, right of the title and left of the header buttons.</summary>
    public RectangleF Wallet(float buttonsLeft) => new(buttonsLeft - UiMetrics.Space3 - WalletWidth, this.Origin.Y + 6f, WalletWidth, FootHeight);

    public bool GoodsScroll => this.Stock > MaxStockRows;

    public bool SaleScroll => this.SaleLines > MaxSaleRows;

    public RectangleF GoodsTrack => new(
        this.Goods.Right - 6f - UiScrollBar.Width + 2f, this.GoodsCaption.Bottom, UiScrollBar.Width, (MaxStockRows * ItemRow.Pitch) - 2f);

    public RectangleF SaleTrack => new(
        this.Sale.Right - 6f - UiScrollBar.Width + 2f, this.SaleCaption.Bottom, UiScrollBar.Width, (MaxSaleRows * ItemRow.CompactPitch) - 2f);

    /// <summary>Gets row <paramref name="visible"/> of the goods, counted from the first one shown.</summary>
    public RectangleF StockRow(int visible) => new(
        this.GoodsCaption.X, this.GoodsCaption.Bottom + (visible * ItemRow.Pitch),
        this.GoodsCaption.Width - (this.GoodsScroll ? ScrollGutter : 0f), ItemRow.Height);

    /// <summary>Gets the stepper of a goods row, at its lower right.</summary>
    public static RectangleF StockStepper(in RectangleF row) =>
        new(row.Right - UiMetrics.Space1 - StepperWidth, row.Bottom - UiMetrics.Space1 - UiStepper.RowHeight, StepperWidth, UiStepper.RowHeight);

    public RectangleF SaleRow(int visible) => new(
        this.SaleCaption.X, this.SaleCaption.Bottom + (visible * ItemRow.CompactPitch),
        this.SaleCaption.Width - (this.SaleScroll ? ScrollGutter : 0f), ItemRow.CompactHeight);

    public static RectangleF SaleStepper(in RectangleF row) =>
        new(row.Right - SumWidth - StepperWidth, row.Y + ((row.Height - UiStepper.RowHeight) * 0.5f), StepperWidth, UiStepper.RowHeight);

    /// <summary>Gets how much of the end of a sale row its stepper and sum take.</summary>
    public static float SaleRowEnd => SumWidth + StepperWidth + UiMetrics.Space2;

    public RectangleF BagCell(int slot) => this.Bag.SlotRect(slot);

    /// <summary>Lays the window out centred on the viewport.</summary>
    public static TradeModalLayout For(int viewportWidth, int viewportHeight, int stock, int stockScroll, int saleLines = 0, int saleScroll = 0) => new(
        new Vector2(MathF.Floor((viewportWidth - Width) * 0.5f), MathF.Max(0f, MathF.Floor((viewportHeight - Height) * 0.5f))),
        stock,
        Math.Clamp(stockScroll, 0, Math.Max(0, stock - MaxStockRows)),
        saleLines,
        Math.Clamp(saleScroll, 0, Math.Max(0, saleLines - MaxSaleRows)));
}
