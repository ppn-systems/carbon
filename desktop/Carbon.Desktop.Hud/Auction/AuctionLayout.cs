// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>Where the parts of the auction window are (ADR-086), for drawing, hit testing and keyboard focus.</summary>
internal readonly record struct AuctionLayout(Vector2 Origin)
{
    public const float Width = 660f;
    public const float Height = 688f;
    public const int TabCount = 3;
    public const int MineRows = 10;
    public const int ClaimRows = AuctionLimits.MaxClaimsShown / 2;

    // Columns of a listing row, from its left edge.
    public const float NameWidth = 214f;
    public const float NameRight = 246f;
    public const float AmountRight = 286f;
    public const float SellerX = 292f;
    public const float SellerWidth = 78f;
    public const float TimeX = 374f;
    public const float MineTimeX = 298f;

    private const float InnerWidth = Width - (2f * UiMetrics.WindowInset);
    private const float LineTop = UiMetrics.WindowContentTop + UiTabStrip.Height + UiMetrics.Space2;
    private const float ListTop = LineTop + UiTextField.Height + UiMetrics.Space2;
    private const float MinePitch = 34f;
    private const float MineTop = LineTop + 20f;
    private const float LowerTop = Height - UiMetrics.WindowInset - 210f;
    private const float SaleWidth = 240f;
    private const float ClaimWidth = (InnerWidth - UiMetrics.Space2) * 0.5f;

    public RectangleF Window => new(this.Origin.X, this.Origin.Y, Width, Height);

    public RectangleF Close => UiWindowFrame.CloseRect(this.Window);

    public RectangleF Tabs => new(this.Left, this.Origin.Y + UiMetrics.WindowContentTop, InnerWidth, UiTabStrip.Height);

    public RectangleF Name => new(this.Left, this.Origin.Y + LineTop, 200f, UiTextField.Height);

    public RectangleF Category => this.After(this.Name, 160f);

    public RectangleF Tier => this.After(this.Category, 90f);

    public RectangleF Sort => this.After(this.Tier, this.Left + InnerWidth - this.Tier.Right - UiMetrics.Space2);

    public RectangleF Pager => new(
        this.Left + MathF.Floor((InnerWidth - 140f) * 0.5f), this.Origin.Y + Height - UiMetrics.WindowInset - UiPager.Height,
        140f, UiPager.Height);

    public RectangleF MineCaption => new(this.Left, this.Origin.Y + LineTop - 4f, InnerWidth, 20f);

    public BagPane Bag => new(this.Origin + new Vector2(UiMetrics.WindowInset, LowerTop), ItemCellSize.Small);

    public RectangleF SaleCard => new(this.Left + InnerWidth - SaleWidth, this.Origin.Y + LowerTop, SaleWidth, 210f);

    public RectangleF SaleCell => new(this.SaleCard.X + UiMetrics.CardInset, this.SaleCard.Y + UiMetrics.CardInset, ItemCell.Small, ItemCell.Small);

    public RectangleF Price => new(this.SaleCell.X, this.SaleCard.Y + 56f, SaleWidth - (2f * UiMetrics.CardInset), UiTextField.Height);

    public RectangleF SaleReason => new(this.SaleCell.X, this.Sell.Y - 20f, this.Price.Width, 18f);

    public RectangleF Sell => new(this.SaleCell.X, this.SaleCard.Bottom - UiMetrics.CardInset - 32f, this.Price.Width, 32f);

    private float Left => this.Origin.X + UiMetrics.WindowInset;

    public static AuctionLayout For(int viewportWidth, int viewportHeight) =>
        new(new Vector2(MathF.Floor((viewportWidth - Width) * 0.5f), MathF.Floor((viewportHeight - Height) * 0.5f)));

    /// <summary>Fee, tax and proceeds, top to bottom.</summary>
    public RectangleF SaleLine(int line) => new(this.Price.X, this.Price.Bottom + 6f + (line * 18f), this.Price.Width, 18f);

    public RectangleF FoundRow(int row) => new(this.Left, this.Origin.Y + ListTop + (row * ItemRow.CompactPitch), InnerWidth, ItemRow.CompactHeight);

    public RectangleF Buy(int row)
    {
        RectangleF line = this.FoundRow(row);
        return new RectangleF(line.Right - 64f, line.Y, 64f, line.Height);
    }

    public RectangleF MineRow(int row) => new(this.Left, this.Origin.Y + MineTop + (row * MinePitch), InnerWidth, MinePitch - 2f);

    public RectangleF Cancel(int row)
    {
        RectangleF line = this.MineRow(row);
        return new RectangleF(line.Right - 84f, line.Y + 2f, 80f, line.Height - 4f);
    }

    /// <summary>Claim entry <paramref name="index"/>: two columns, filled top to bottom.</summary>
    public RectangleF ClaimRow(int index) => new(
        this.Left + (index / ClaimRows * (ClaimWidth + UiMetrics.Space2)),
        this.Origin.Y + LineTop + (index % ClaimRows * ItemRow.CompactPitch), ClaimWidth, ItemRow.CompactHeight);

    public RectangleF Claim(int index)
    {
        RectangleF entry = this.ClaimRow(index);
        return new RectangleF(entry.Right - 68f, entry.Y, 64f, entry.Height);
    }

    /// <summary>What is at <paramref name="point"/> on <paramref name="tab"/>; <paramref name="index"/> is the row, slot or tab.</summary>
    public AuctionTarget HitTest(Vector2 point, AuctionTab tab, out int index)
    {
        index = 0;
        if (this.Close.Contains(point))
        {
            return AuctionTarget.Close;
        }

        int hit = UiTabStrip.HitTest(this.Tabs, TabCount, point);
        if (hit >= 0)
        {
            index = hit;
            return AuctionTarget.Tab;
        }

        return tab switch
        {
            AuctionTab.Search => this.HitSearch(point, out index),
            AuctionTab.Mine => this.HitMine(point, out index),
            AuctionTab.Claims or _ => this.HitClaims(point, out index),
        };
    }

    private RectangleF After(RectangleF previous, float width) => new(previous.Right + UiMetrics.Space2, previous.Y, width, previous.Height);

    private AuctionTarget HitSearch(Vector2 point, out int index)
    {
        index = 0;
        if (this.Name.Contains(point))
        {
            return AuctionTarget.Name;
        }

        if (this.Category.Contains(point))
        {
            return AuctionTarget.Category;
        }

        if (this.Tier.Contains(point))
        {
            return AuctionTarget.Tier;
        }

        if (this.Sort.Contains(point))
        {
            return AuctionTarget.Sort;
        }

        if (UiPager.PreviousRect(this.Pager).Contains(point))
        {
            return AuctionTarget.Previous;
        }

        if (UiPager.NextRect(this.Pager).Contains(point))
        {
            return AuctionTarget.Next;
        }

        for (int i = 0; i < AuctionLimits.PageSize; i++)
        {
            if (this.Buy(i).Contains(point))
            {
                index = i;
                return AuctionTarget.Buy;
            }
        }

        return AuctionTarget.None;
    }

    private AuctionTarget HitMine(Vector2 point, out int index)
    {
        for (index = 0; index < MineRows; index++)
        {
            if (this.Cancel(index).Contains(point))
            {
                return AuctionTarget.Cancel;
            }
        }

        if (this.Bag.TryHit(point, out index))
        {
            return AuctionTarget.BagSlot;
        }

        index = 0;
        return this.Price.Contains(point) ? AuctionTarget.Price : this.Sell.Contains(point) ? AuctionTarget.Sell : AuctionTarget.None;
    }

    private AuctionTarget HitClaims(Vector2 point, out int index)
    {
        for (index = 0; index < AuctionLimits.MaxClaimsShown; index++)
        {
            if (this.Claim(index).Contains(point))
            {
                return AuctionTarget.Claim;
            }
        }

        index = 0;
        return AuctionTarget.None;
    }
}
