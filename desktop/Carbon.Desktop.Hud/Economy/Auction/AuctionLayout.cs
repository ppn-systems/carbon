// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Auctions;
using Carbon.Desktop.Hud.Economy.Auction.Browsing;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Auction;

/// <summary>
/// Where the parts of the auction window are (ADR-086), for drawing, hit testing and keyboard focus: the goods on the
/// left, the one thing that is chosen in the pane on the right.
/// </summary>
internal readonly record struct AuctionLayout(Vector2 Origin)
{
    public const float Width = 960f;
    public const float Height = 640f;
    public const int TabCount = 3;
    public const int MineRows = 10;
    public const float RowHeight = 44f;
    public const float OptionHeight = 24f;
    public const int ClaimsInView = 22;

    private const float RowPitch = 46f;
    private const float InnerWidth = Width - (2f * UiMetrics.WindowInset);
    private const float PaneWidth = 296f;
    private const float GoodsWidth = InnerWidth - PaneWidth - UiMetrics.Space2;
    private const float ColumnWidth = (GoodsWidth - UiMetrics.Space2) * 0.5f;
    private const float ClaimWidth = (InnerWidth - UiMetrics.Space2 - 10f) * 0.5f;
    private const float LineTop = UiMetrics.WindowContentTop + UiTabStrip.Height + UiMetrics.Space2;
    private const float ListTop = LineTop + UiTextField.Height + UiMetrics.Space2;
    private const float MineTop = LineTop + 24f;
    private const float ButtonHeight = 36f;

    public RectangleF Window => new(this.Origin.X, this.Origin.Y, Width, Height);

    public RectangleF Close => UiWindowFrame.CloseRect(this.Window);

    public RectangleF Tabs => new(this.Left, this.Origin.Y + UiMetrics.WindowContentTop, InnerWidth, UiTabStrip.Height);

    public RectangleF Name => new(this.Left, this.Origin.Y + LineTop, 200f, UiTextField.Height);

    public RectangleF Category => this.After(this.Name, 150f);

    public RectangleF Tier => this.After(this.Category, 100f);

    public RectangleF Sort => this.After(this.Tier, this.Left + GoodsWidth - this.Tier.Right - UiMetrics.Space2);

    public RectangleF Pager => new(this.Left + MathF.Floor((GoodsWidth - 140f) * 0.5f), this.Bottom - UiPager.Height, 140f, UiPager.Height);

    public RectangleF Total => new(this.Left, this.Pager.Y, this.Pager.X - this.Left, UiPager.Height);

    /// <summary>The list of the search page, where its empty line stands.</summary>
    public RectangleF Goods => new(this.Left, this.Origin.Y + ListTop, GoodsWidth, (10f * RowPitch) - 2f);

    public RectangleF Pane => new(this.Left + InnerWidth - PaneWidth, this.Origin.Y + LineTop, PaneWidth, this.Bottom - this.Origin.Y - LineTop);

    public RectangleF Stage => new(this.Pane.X + UiMetrics.CardInset, this.Pane.Y + UiMetrics.CardInset, PaneWidth - (2f * UiMetrics.CardInset), 112f);

    public RectangleF PaneButton => new(
        this.Stage.X, this.Pane.Bottom - UiMetrics.CardInset - ButtonHeight, this.Stage.Width, ButtonHeight);

    /// <summary>Gets a line of words in the pane, under what stands on the stage.</summary>
    public RectangleF PaneLine(int line) => new(this.Stage.X, this.Stage.Bottom + 36f + (line * 22f), this.Stage.Width, 20f);

    /// <summary>The line above the pane's button: why it is off.</summary>
    public RectangleF PaneReason => new(this.Stage.X, this.PaneButton.Y - 26f, this.Stage.Width, 20f);

    public RectangleF Price => new(this.Stage.X, this.Stage.Bottom + 36f, this.Stage.Width, UiTextField.Height);

    public RectangleF MineCaption => new(this.Left, this.Origin.Y + LineTop, GoodsWidth, 20f);

    public BagPane Bag => new(new Vector2(this.Left, this.Origin.Y + MineTop + (MineRows / 2 * RowPitch) + UiMetrics.Space2), ItemCellSize.Small);

    public RectangleF ClaimTrack => new(this.Left + InnerWidth - UiScrollBar.Width, this.Origin.Y + LineTop, UiScrollBar.Width, (ClaimsInView / 2 * RowPitch) - 2f);

    private float Left => this.Origin.X + UiMetrics.WindowInset;

    private float Bottom => this.Origin.Y + Height - UiMetrics.WindowInset;

    public static AuctionLayout For(int viewportWidth, int viewportHeight) =>
        new(new Vector2(MathF.Floor((viewportWidth - Width) * 0.5f), MathF.Floor((viewportHeight - Height) * 0.5f)));

    /// <summary>Listing <paramref name="index"/> of a search page: two columns of ten.</summary>
    public RectangleF Found(int index) => this.Cell(index, AuctionLimits.PageSize / 2, ListTop, ColumnWidth);

    /// <summary>Own listing <paramref name="index"/>: two columns of five.</summary>
    public RectangleF Mine(int index) => this.Cell(index, MineRows / 2, MineTop, ColumnWidth);

    /// <summary>Claim <paramref name="index"/> of what shows: two columns, row by row.</summary>
    public RectangleF Claim(int index) => new(
        this.Left + (index % 2 * (ClaimWidth + UiMetrics.Space2)), this.Origin.Y + LineTop + (index / 2 * RowPitch), ClaimWidth, RowHeight);

    public RectangleF ClaimButton(int index)
    {
        RectangleF row = this.Claim(index);
        return new RectangleF(row.Right - 92f, row.Y + 7f, 84f, 30f);
    }

    /// <summary>The chip of <paramref name="filter"/>.</summary>
    public RectangleF Chip(AuctionFilter filter) => filter switch
    {
        AuctionFilter.Category => this.Category,
        AuctionFilter.Tier => this.Tier,
        AuctionFilter.Sort => this.Sort,
        AuctionFilter.None or _ => default,
    };

    /// <summary>The list of <paramref name="filter"/> below its chip.</summary>
    public RectangleF List(AuctionFilter filter)
    {
        RectangleF chip = this.Chip(filter);
        return new RectangleF(chip.X, chip.Bottom + 2f, MathF.Max(chip.Width, 150f), (AuctionFilterChoices.Count(filter) * OptionHeight) + 8f);
    }

    public RectangleF Option(AuctionFilter filter, int index)
    {
        RectangleF list = this.List(filter);
        return new RectangleF(list.X + 4f, list.Y + 4f + (index * OptionHeight), list.Width - 8f, OptionHeight);
    }

    private RectangleF After(RectangleF previous, float width) => new(previous.Right + UiMetrics.Space2, previous.Y, width, previous.Height);

    private RectangleF Cell(int index, int rows, float top, float width) => new(
        this.Left + (index / rows * (width + UiMetrics.Space2)), this.Origin.Y + top + (index % rows * RowPitch), width, RowHeight);
}
