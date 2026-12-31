// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.LuckyWheel;

/// <summary>Where the parts of the Lucky Wheel window are (ADR-082): the wheel on the left, the prizes on the right.</summary>
internal readonly record struct LuckyWheelLayout(Vector2 Origin)
{
    public const float Width = 648f;
    public const float Height = 576f;
    public const float WheelRadius = 168f;
    public const float BezelRadius = 182f;
    public const float HubRadius = 32f;
    public const float IconRadius = 122f;
    public const float AmountRadius = 84f;
    public const int ShowcaseColumns = 5;

    private const float WheelWidth = 396f;
    private const float WheelHeight = 388f;
    private const float StripTop = UiMetrics.WindowContentTop;
    private const float StripHeight = 28f;
    private const float CardTop = StripTop + StripHeight + UiMetrics.Space2;
    private const float SideLeft = UiMetrics.WindowInset + WheelWidth + UiMetrics.Space2;
    private const float SideWidth = Width - SideLeft - UiMetrics.WindowInset;
    private const float ButtonHeight = 44f;
    private const float InnerWidth = Width - (2f * UiMetrics.WindowInset);
    private const float ButtonTop = Height - UiMetrics.WindowInset - ButtonHeight;
    private const float ButtonWidth = (InnerWidth - UiMetrics.Space2) * 0.5f;
    private const float GrandPitch = ItemCell.Large + 6f;

    public RectangleF Window => new(this.Origin.X, this.Origin.Y, Width, Height);

    public RectangleF Close => UiWindowFrame.CloseRect(this.Window);

    public RectangleF Strip => new(this.Left, this.Origin.Y + StripTop, InnerWidth, StripHeight);

    public RectangleF WheelCard => new(this.Left, this.Origin.Y + CardTop, WheelWidth, WheelHeight);

    public Vector2 WheelCenter => new(this.Left + (WheelWidth * 0.5f), this.Origin.Y + CardTop + 200f);

    public RectangleF PrizeCard => new(this.Origin.X + SideLeft, this.Origin.Y + CardTop, SideWidth, WheelHeight);

    public RectangleF GrandCaption => this.Caption(UiMetrics.CardInset);

    public RectangleF PrizeCaption => this.Caption(UiMetrics.CardInset + 24f + (2f * GrandPitch));

    /// <summary>The prizes under the grand ones.</summary>
    public CellGrid Prizes(int count) => new(
        new Vector2(this.PrizeCaption.X, this.PrizeCaption.Bottom + 4f), ItemCellSize.Medium, count, Columns: 4);

    public RectangleF Status => new(this.Left, this.Origin.Y + ButtonTop - 40f, InnerWidth, 32f);

    public RectangleF SpinOne => new(this.Left, this.Origin.Y + ButtonTop, ButtonWidth, ButtonHeight);

    public RectangleF SpinMany => new(this.Left + ButtonWidth + UiMetrics.Space2, this.Origin.Y + ButtonTop, ButtonWidth, ButtonHeight);

    public RectangleF Skip => new(this.Origin.X + ((Width - ButtonWidth) * 0.5f), this.Origin.Y + ButtonTop, ButtonWidth, ButtonHeight);

    public RectangleF Showcase => new(this.Left + (UiMetrics.Space2 * 2f), this.Origin.Y + CardTop + 28f, WheelWidth - (UiMetrics.Space2 * 4f), 332f);

    public RectangleF Dismiss
    {
        get
        {
            RectangleF card = this.Showcase;
            return new RectangleF(card.X + ((card.Width - 168f) * 0.5f), card.Bottom - 46f, 168f, 34f);
        }
    }

    private float Left => this.Origin.X + UiMetrics.WindowInset;

    public static LuckyWheelLayout For(int viewportWidth, int viewportHeight) =>
        new(new Vector2(MathF.Round((viewportWidth - Width) * 0.5f), MathF.Round((viewportHeight - Height) * 0.5f)));

    /// <summary>The cell of grand prize <paramref name="index"/>, with its name to the right.</summary>
    public RectangleF Grand(int index) => new(
        this.GrandCaption.X, this.GrandCaption.Bottom + 4f + (index * GrandPitch), ItemCell.Large, ItemCell.Large);

    /// <summary>The cell <paramref name="index"/> of the won prizes; one prize stands alone in the middle.</summary>
    public RectangleF Won(int index, int count)
    {
        RectangleF card = this.Showcase;
        int columns = Math.Min(count, ShowcaseColumns);
        float wide = (columns * ItemCell.Large) + ((columns - 1) * ItemCell.Gap);
        return new RectangleF(
            MathF.Floor(card.X + ((card.Width - wide) * 0.5f)) + (index % ShowcaseColumns * (ItemCell.Large + ItemCell.Gap)),
            card.Y + 56f + (index / ShowcaseColumns * (ItemCell.Large + ItemCell.Gap)),
            ItemCell.Large,
            ItemCell.Large);
    }

    private RectangleF Caption(float top) => new(
        this.PrizeCard.X + UiMetrics.CardInset, this.PrizeCard.Y + top, SideWidth - (2f * UiMetrics.CardInset), 18f);
}
