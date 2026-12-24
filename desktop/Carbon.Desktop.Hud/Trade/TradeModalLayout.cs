// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Trade;

/// <summary>
/// Layout of the trader window (<see cref="TradeModalWidget"/>, ADR-025): panel size, the stock list and its scrollbar,
/// the bag grid, the cart and sell cards and the footer buttons. Pure geometry shared by drawing and hit-testing;
/// extracted from the widget with values unchanged.
/// </summary>
internal readonly record struct TradeModalLayout(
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
    /// <summary>Most stock rows shown at once before scrolling.</summary>
    internal const int MaxStockRows = 8;
    internal const float PanelW = 760f;
    internal const float PanelH = 652f;
    internal const float RowH = 40f;
    internal const float RowGap = 3f;
    internal const float Cell = 50f;
    internal const int BagColumns = 6;
    internal const float ButtonW = 112f;
    internal const float ButtonH = 28f;
    internal const float BasketY = 456f;
    internal const float BasketH = 148f;
    internal const float LineH = 23f;
    internal const float LineStep = 25f;
    internal const float ActionW = 90f;
    internal const float ClearW = 64f;

    public bool HasScrollbar => this.TotalStock > MaxStockRows;

    public RectangleF StockRow(int visibleIndex) =>
        new(this.Ox + 24f, this.Oy + 74f + (visibleIndex * (RowH + RowGap)), 360f, RowH);

    public RectangleF BagCell(int bagSlot) =>
        new(this.Ox + 432f + (bagSlot % BagColumns * (Cell + 1f)), this.Oy + 74f + (bagSlot / BagColumns * (Cell + 1f)), Cell, Cell);

    internal static TradeModalLayout BuildLayout(int viewportWidth, int viewportHeight, int totalStock, int stockScrollOffset)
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

    internal static (float X, float Y) Origin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Max(0f, MathF.Floor((viewportHeight - PanelH) * 0.5f)));

    internal static int ClampScroll(int scrollOffset, int totalStock)
    {
        int maxScroll = Math.Max(0, totalStock - MaxStockRows);
        return Math.Clamp(scrollOffset, 0, maxScroll);
    }

    internal static RectangleF CloseRect(float ox, float oy) => UiWindowFrame.CloseRect(new RectangleF(ox, oy, PanelW, PanelH));

    internal static RectangleF LineRect(RectangleF card, int index) => new(card.X + 8f, card.Y + 26f + (index * LineStep), card.Width - 16f, LineH);

    internal static RectangleF MinusRect(RectangleF line) => new(line.Right - 130f, line.Y + 2f, 20f, LineH - 4f);

    internal static RectangleF PlusRect(RectangleF line) => new(line.Right - 76f, line.Y + 2f, 20f, LineH - 4f);

    /// <summary>The first basket or cart line shown, for a stored scroll that may have outrun its lines.</summary>
    internal static int LineScroll(int scroll, int lines, int visible) => Math.Clamp(scroll, 0, Math.Max(0, lines - visible));

    // The cart's header also holds the wallet, so its arrows sit further left.
    internal static RectangleF LinesUpRect(RectangleF card, bool isBuy) => new(card.Right - (isBuy ? 196f : 170f), card.Y + 4f, 20f, 19f);

    internal static RectangleF LinesDownRect(RectangleF card, bool isBuy) => new(card.Right - (isBuy ? 172f : 146f), card.Y + 4f, 20f, 19f);

    internal static RectangleF MaterialsRect(RectangleF sellCard) => new(sellCard.Right - 118f, sellCard.Y + 4f, 110f, 19f);

    internal static RectangleF ActionRect(RectangleF card) => new(card.Right - 10f - ActionW, card.Bottom - 32f, ActionW, 24f);

    internal static RectangleF ClearRect(RectangleF card) => new(card.Right - 16f - ActionW - ClearW, card.Bottom - 32f, ClearW, 24f);
}
