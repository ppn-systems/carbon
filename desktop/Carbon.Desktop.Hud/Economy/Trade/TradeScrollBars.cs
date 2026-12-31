// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Trade;

/// <summary>The scroll bars of the goods and of the sale. Where each list stands is kept by its owner; the bars follow it.</summary>
internal sealed class TradeScrollBars
{
    private const float EndHeight = 6f;
    private const float EndWidth = UiScrollBar.HitWidth;

    private readonly UiScrollBar _goodsBar = new();
    private readonly UiScrollBar _saleBar = new();
    private readonly ScrollRange _goods = new();
    private readonly ScrollRange _sale = new();

    /// <summary>Gets the end of a track that shows the rows before, where Enter pages back.</summary>
    public static RectangleF TopEnd(in RectangleF track) => new(track.X - ((EndWidth - track.Width) * 0.5f), track.Y, EndWidth, EndHeight);

    /// <summary>Gets the end of a track that shows the rows after.</summary>
    public static RectangleF BottomEnd(in RectangleF track) => TopEnd(in track) with { Y = track.Bottom - EndHeight };

    public void Follow(in TradeModalLayout layout)
    {
        _goods.Resize(layout.Stock, TradeModalLayout.MaxStockRows);
        _ = _goods.MoveTo(layout.FirstStock);
        _sale.Resize(layout.SaleLines, TradeModalLayout.MaxSaleRows);
        _ = _sale.MoveTo(layout.FirstSale);
    }

    public void DrawGoods(in HudWindowFrame f, in TradeView view) => _goodsBar.Draw(f.SpriteBatch, f.Skin, view.Layout.GoodsTrack, _goods, view.Mouse);

    public void DrawSale(in HudWindowFrame f, in TradeView view) => _saleBar.Draw(f.SpriteBatch, f.Skin, view.Layout.SaleTrack, _sale, view.Mouse);

    /// <summary>
    /// Follows the pointer on either bar. Returns whether the pointer is the bars', and the first row each list should
    /// show now.
    /// </summary>
    public bool HandlePointer(in TradeModalLayout layout, Vector2 mouse, bool pressed, bool down, out int firstStock, out int firstSale)
    {
        this.Follow(in layout);
        bool goods = _goodsBar.HandlePointer(layout.GoodsTrack, _goods, mouse, pressed, down);
        bool sale = _saleBar.HandlePointer(layout.SaleTrack, _sale, mouse, pressed, down);
        firstStock = _goods.First;
        firstSale = _sale.First;
        return goods || sale;
    }
}
