// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Economy.Trading;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.PlayerTrade;

/// <summary>
/// Where the parts of the player trade window are (ADR-059), for drawing, hit testing and keyboard focus: my offer and the
/// partner's side by side, the bag below, the gold steps and the Lock, Confirm and Cancel buttons at the bottom.
/// </summary>
internal readonly record struct PlayerTradeLayout(Vector2 Origin)
{
    public const float Width = 484f;
    public const float Height = 608f;
    public const int OfferColumns = 3;
    public const int OfferLines = TradeAgreement.MaxLines;

    private const float OfferWidth = 222f;
    private const float OfferHeight = 220f;
    private const float ChipHeight = 26f;
    private const float ChipGap = 4f;
    private const float ButtonHeight = 32f;
    private const float InnerWidth = Width - (2f * UiMetrics.WindowInset);
    private const float BagTop = UiMetrics.WindowContentTop + OfferHeight + UiMetrics.Space2;
    private const float ChipTop = Height - UiMetrics.WindowInset - ButtonHeight - 10f - ChipHeight;

    /// <summary>Gets the gold each chip adds (left click) or takes away (right click); the chip after them clears.</summary>
    public static ReadOnlySpan<long> GoldSteps => [1L, 10L, 100L, 1_000L];

    public static int GoldChipCount => GoldSteps.Length + 1;

    public RectangleF Window => new(this.Origin.X, this.Origin.Y, Width, Height);

    public RectangleF Close => UiWindowFrame.CloseRect(this.Window);

    public BagPane Bag => new(this.Origin + new Vector2(UiMetrics.WindowInset, BagTop), ItemCellSize.Medium);

    public static PlayerTradeLayout For(int viewportWidth, int viewportHeight) =>
        new(new Vector2(MathF.Floor((viewportWidth - Width) * 0.5f), MathF.Floor((viewportHeight - Height) * 0.5f)));

    public RectangleF OfferCard(bool mine) => new(
        this.Origin.X + UiMetrics.WindowInset + (mine ? 0f : InnerWidth - OfferWidth), this.Origin.Y + UiMetrics.WindowContentTop,
        OfferWidth, OfferHeight);

    public RectangleF Caption(bool mine)
    {
        RectangleF card = this.OfferCard(mine);
        return new RectangleF(card.X + UiMetrics.CardInset, card.Y + UiMetrics.CardInset, card.Width - (2f * UiMetrics.CardInset), CaptionLine.Height);
    }

    public CellGrid Offer(bool mine)
    {
        CellGrid grid = new(default, ItemCellSize.Medium, OfferLines, OfferColumns);
        RectangleF caption = this.Caption(mine);
        float x = this.OfferCard(mine).X + MathF.Floor((OfferWidth - grid.Width) * 0.5f);
        return grid with { Origin = new Vector2(x, caption.Bottom + 4f) };
    }

    public RectangleF Gold(bool mine)
    {
        RectangleF card = this.OfferCard(mine);
        return new RectangleF(card.X + UiMetrics.CardInset, card.Bottom - UiMetrics.CardInset - 20f, card.Width - (2f * UiMetrics.CardInset), 20f);
    }

    public RectangleF GoldChip(int index)
    {
        float width = MathF.Floor((InnerWidth - ((GoldChipCount - 1) * ChipGap)) / GoldChipCount);
        return new RectangleF(this.Origin.X + UiMetrics.WindowInset + (index * (width + ChipGap)), this.Origin.Y + ChipTop, width, ChipHeight);
    }

    /// <summary>The Lock, Confirm or Cancel button.</summary>
    public RectangleF Button(PlayerTradeTarget button)
    {
        float width = MathF.Floor((InnerWidth - (2f * UiMetrics.Space2)) / 3f);
        int index = button == PlayerTradeTarget.Lock ? 0 : button == PlayerTradeTarget.Confirm ? 1 : 2;
        return new RectangleF(
            this.Origin.X + UiMetrics.WindowInset + (index * (width + UiMetrics.Space2)),
            this.Origin.Y + Height - UiMetrics.WindowInset - ButtonHeight, width, ButtonHeight);
    }

    /// <summary>What <paramref name="mouse"/> is over; <paramref name="index"/> is the slot, line or chip.</summary>
    public PlayerTradeTarget HitTest(Vector2 mouse, out int index)
    {
        index = -1;
        if (this.Close.Contains(mouse) || this.Button(PlayerTradeTarget.Cancel).Contains(mouse))
        {
            return PlayerTradeTarget.Cancel;
        }

        if (this.Button(PlayerTradeTarget.Lock).Contains(mouse))
        {
            return PlayerTradeTarget.Lock;
        }

        if (this.Button(PlayerTradeTarget.Confirm).Contains(mouse))
        {
            return PlayerTradeTarget.Confirm;
        }

        if (this.Offer(mine: true).TryHit(mouse, out index))
        {
            return PlayerTradeTarget.MyOffer;
        }

        if (this.Offer(mine: false).TryHit(mouse, out index))
        {
            return PlayerTradeTarget.TheirOffer;
        }

        for (int i = 0; i < GoldChipCount; i++)
        {
            if (this.GoldChip(i).Contains(mouse))
            {
                index = i;
                return PlayerTradeTarget.GoldChip;
            }
        }

        return this.Bag.TryHit(mouse, out index) ? PlayerTradeTarget.Bag : PlayerTradeTarget.None;
    }
}
