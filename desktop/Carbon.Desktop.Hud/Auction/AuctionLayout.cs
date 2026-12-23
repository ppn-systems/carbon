// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>What the pointer is over in the auction window.</summary>
public enum AuctionTarget
{
    /// <summary>Nothing that reacts.</summary>
    None,

    /// <summary>The close button.</summary>
    Close,

    /// <summary>A tab; the index is the tab.</summary>
    Tab,

    /// <summary>The name search box.</summary>
    Name,

    /// <summary>The category filter.</summary>
    Category,

    /// <summary>The tier filter.</summary>
    Tier,

    /// <summary>The order button.</summary>
    Sort,

    /// <summary>The buy button of a search row.</summary>
    Buy,

    /// <summary>The previous page button.</summary>
    Previous,

    /// <summary>The next page button.</summary>
    Next,

    /// <summary>The cancel button of an own listing.</summary>
    Cancel,

    /// <summary>A bag slot of the sell panel.</summary>
    BagSlot,

    /// <summary>The price box.</summary>
    Price,

    /// <summary>The sell button.</summary>
    Sell,

    /// <summary>The claim button of a claim box entry.</summary>
    Claim,
}

/// <summary>Layout of the auction window (ADR-086), shared by drawing and hit testing.</summary>
public static class AuctionLayout
{
    /// <summary>Window width.</summary>
    public const float PanelW = 660f;

    /// <summary>Window height.</summary>
    public const float PanelH = 600f;

    /// <summary>Own listings the window has rows for.</summary>
    public const int MineRows = 10;

    /// <summary>Claims in one column of the claim box.</summary>
    public const int ClaimRows = AuctionLimits.MaxClaimsShown / 2;

    private const int Columns = PlayerInventoryLayout.HotbarCount;
    private const float Slot = 34f;
    private const float Gap = 4f;
    private const float Row = 22f;
    private const float SearchTop = 112f;
    private const float MineTop = 96f;
    private const float BagTop = 326f;
    private const float ClaimTop = 100f;

    /// <summary>Gets the window's top-left corner, centred.</summary>
    public static (float Ox, float Oy) Origin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Floor((viewportHeight - PanelH) * 0.5f));

    /// <summary>Gets the close button.</summary>
    public static RectangleF CloseRect(float ox, float oy) => new(ox + PanelW - 34f, oy + 10f, 24f, 24f);

    /// <summary>Gets tab <paramref name="index"/>.</summary>
    public static RectangleF TabRect(float ox, float oy, int index) => new(ox + 16f + (index * 160f), oy + 40f, 154f, 26f);

    /// <summary>Gets the name search box.</summary>
    public static RectangleF NameRect(float ox, float oy) => new(ox + 16f, oy + 76f, 220f, 28f);

    /// <summary>Gets the category filter.</summary>
    public static RectangleF CategoryRect(float ox, float oy) => new(ox + 242f, oy + 76f, 160f, 28f);

    /// <summary>Gets the tier filter.</summary>
    public static RectangleF TierRect(float ox, float oy) => new(ox + 408f, oy + 76f, 90f, 28f);

    /// <summary>Gets the order button.</summary>
    public static RectangleF SortRect(float ox, float oy) => new(ox + 504f, oy + 76f, 140f, 28f);

    /// <summary>Gets search row <paramref name="row"/>.</summary>
    public static RectangleF FoundRow(float ox, float oy, int row) => new(ox + 16f, oy + SearchTop + (row * Row), PanelW - 32f, Row - 2f);

    /// <summary>Gets the buy button of search row <paramref name="row"/>.</summary>
    public static RectangleF BuyRect(float ox, float oy, int row) => new(ox + PanelW - 112f, oy + SearchTop + (row * Row), 96f, Row - 2f);

    /// <summary>Gets the previous page button.</summary>
    public static RectangleF PreviousRect(float ox, float oy) => new(ox + 16f, oy + 562f, 90f, 26f);

    /// <summary>Gets the next page button.</summary>
    public static RectangleF NextRect(float ox, float oy) => new(ox + PanelW - 106f, oy + 562f, 90f, 26f);

    /// <summary>Gets own listing row <paramref name="row"/>.</summary>
    public static RectangleF MineRow(float ox, float oy, int row) => new(ox + 16f, oy + MineTop + (row * Row), PanelW - 32f, Row - 2f);

    /// <summary>Gets the cancel button of own listing row <paramref name="row"/>.</summary>
    public static RectangleF CancelRect(float ox, float oy, int row) => new(ox + PanelW - 112f, oy + MineTop + (row * Row), 96f, Row - 2f);

    /// <summary>Gets bag slot <paramref name="index"/> of the sell panel (hotbar row first).</summary>
    public static RectangleF BagRect(float ox, float oy, int index) =>
        new(ox + 16f + (index % Columns * (Slot + Gap)), oy + BagTop + (index / Columns * (Slot + Gap)), Slot, Slot);

    /// <summary>Gets the price box.</summary>
    public static RectangleF PriceRect(float ox, float oy) => new(ox + 380f, oy + BagTop + 20f, 264f, 28f);

    /// <summary>Gets line <paramref name="line"/> of the sell panel: fee, tax, proceeds.</summary>
    public static RectangleF SellLine(float ox, float oy, int line) => new(ox + 380f, oy + BagTop + 56f + (line * 20f), 264f, 18f);

    /// <summary>Gets the sell button.</summary>
    public static RectangleF SellRect(float ox, float oy) => new(ox + 380f, oy + BagTop + 120f, 264f, 30f);

    /// <summary>Gets claim entry <paramref name="index"/>: two columns, filled top to bottom.</summary>
    public static RectangleF ClaimRect(float ox, float oy, int index) =>
        new(ox + 16f + (index / ClaimRows * 318f), oy + ClaimTop + (index % ClaimRows * Row), 310f, Row - 2f);

    /// <summary>Gets the button of claim entry <paramref name="index"/>.</summary>
    public static RectangleF ClaimButton(float ox, float oy, int index)
    {
        RectangleF entry = ClaimRect(ox, oy, index);
        return new RectangleF(entry.Right - 72f, entry.Y, 72f, entry.Height);
    }

    /// <summary>Gets whether <paramref name="point"/> is inside the window.</summary>
    public static bool Contains(Vector2 point, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        return new RectangleF(ox, oy, PanelW, PanelH).Contains(point);
    }

    /// <summary>Gets what is at <paramref name="point"/> on <paramref name="tab"/>.</summary>
    /// <param name="point">Screen point.</param>
    /// <param name="viewportWidth">Viewport width.</param>
    /// <param name="viewportHeight">Viewport height.</param>
    /// <param name="tab">Tab shown.</param>
    /// <param name="index">Row, slot or tab index.</param>
    /// <returns>The target.</returns>
    public static AuctionTarget HitTest(Vector2 point, int viewportWidth, int viewportHeight, AuctionTab tab, out int index)
    {
        (float ox, float oy) = Origin(viewportWidth, viewportHeight);
        index = 0;
        if (CloseRect(ox, oy).Contains(point))
        {
            return AuctionTarget.Close;
        }

        for (int i = 0; i < 3; i++)
        {
            if (TabRect(ox, oy, i).Contains(point))
            {
                index = i;
                return AuctionTarget.Tab;
            }
        }

        switch (tab)
        {
            case AuctionTab.Search:
                if (NameRect(ox, oy).Contains(point))
                {
                    return AuctionTarget.Name;
                }

                if (CategoryRect(ox, oy).Contains(point))
                {
                    return AuctionTarget.Category;
                }

                if (TierRect(ox, oy).Contains(point))
                {
                    return AuctionTarget.Tier;
                }

                if (SortRect(ox, oy).Contains(point))
                {
                    return AuctionTarget.Sort;
                }

                if (PreviousRect(ox, oy).Contains(point))
                {
                    return AuctionTarget.Previous;
                }

                if (NextRect(ox, oy).Contains(point))
                {
                    return AuctionTarget.Next;
                }

                for (int i = 0; i < AuctionLimits.PageSize; i++)
                {
                    if (BuyRect(ox, oy, i).Contains(point))
                    {
                        index = i;
                        return AuctionTarget.Buy;
                    }
                }

                break;
            case AuctionTab.Mine:
                for (int i = 0; i < MineRows; i++)
                {
                    if (CancelRect(ox, oy, i).Contains(point))
                    {
                        index = i;
                        return AuctionTarget.Cancel;
                    }
                }

                for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
                {
                    if (BagRect(ox, oy, i).Contains(point))
                    {
                        index = i;
                        return AuctionTarget.BagSlot;
                    }
                }

                if (PriceRect(ox, oy).Contains(point))
                {
                    return AuctionTarget.Price;
                }

                if (SellRect(ox, oy).Contains(point))
                {
                    return AuctionTarget.Sell;
                }

                break;
            case AuctionTab.Claims:
            default:
                for (int i = 0; i < AuctionLimits.MaxClaimsShown; i++)
                {
                    if (ClaimButton(ox, oy, i).Contains(point))
                    {
                        index = i;
                        return AuctionTarget.Claim;
                    }
                }

                break;
        }

        return AuctionTarget.None;
    }
}
