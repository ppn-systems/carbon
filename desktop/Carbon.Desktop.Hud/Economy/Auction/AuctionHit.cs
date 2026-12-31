// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Items.Auctions;
using Carbon.Desktop.Hud.Economy.Auction.Browsing;
using Carbon.Desktop.Ui.Controls;

namespace Carbon.Desktop.Hud.Economy.Auction;

/// <summary>What is under a point of the auction window, by the layout and by what is open.</summary>
internal static class AuctionHit
{
    /// <summary>What is at <paramref name="point"/>; <paramref name="index"/> is the row, slot, tab or choice.</summary>
    public static AuctionTarget Test(in AuctionLayout layout, Vector2 point, AuctionViewState view, out int index)
    {
        index = 0;
        if (view.Open != AuctionFilter.None)
        {
            for (index = 0; index < AuctionFilterChoices.Count(view.Open); index++)
            {
                if (layout.Option(view.Open, index).Contains(point))
                {
                    return AuctionTarget.Option;
                }
            }

            index = 0;
        }

        if (layout.Close.Contains(point))
        {
            return AuctionTarget.Close;
        }

        int tab = UiTabStrip.HitTest(layout.Tabs, AuctionLayout.TabCount, point);
        if (tab >= 0)
        {
            index = tab;
            return AuctionTarget.Tab;
        }

        return view.Tab switch
        {
            AuctionTab.Search => Search(in layout, point, out index),
            AuctionTab.Mine => Mine(in layout, point, out index),
            AuctionTab.Claims or _ => Claims(in layout, point, view.ClaimRows.First * 2, out index),
        };
    }

    private static AuctionTarget Search(in AuctionLayout layout, Vector2 point, out int index)
    {
        index = 0;
        if (layout.Name.Contains(point))
        {
            return AuctionTarget.Name;
        }

        for (AuctionFilter filter = AuctionFilter.Category; filter <= AuctionFilter.Sort; filter++)
        {
            if (layout.Chip(filter).Contains(point))
            {
                index = (int)filter;
                return AuctionTarget.Filter;
            }
        }

        if (layout.PaneButton.Contains(point))
        {
            return AuctionTarget.Buy;
        }

        if (UiPager.PreviousRect(layout.Pager).Contains(point))
        {
            return AuctionTarget.Previous;
        }

        if (UiPager.NextRect(layout.Pager).Contains(point))
        {
            return AuctionTarget.Next;
        }

        for (index = 0; index < AuctionLimits.PageSize; index++)
        {
            if (layout.Found(index).Contains(point))
            {
                return AuctionTarget.Row;
            }
        }

        index = 0;
        return AuctionTarget.None;
    }

    private static AuctionTarget Mine(in AuctionLayout layout, Vector2 point, out int index)
    {
        for (index = 0; index < AuctionLayout.MineRows; index++)
        {
            if (layout.Mine(index).Contains(point))
            {
                return AuctionTarget.Row;
            }
        }

        if (layout.Bag.TryHit(point, out index))
        {
            return AuctionTarget.BagSlot;
        }

        index = 0;
        return layout.Price.Contains(point) ? AuctionTarget.Price
            : layout.PaneButton.Contains(point) ? AuctionTarget.PaneButton
            : AuctionTarget.None;
    }

    private static AuctionTarget Claims(in AuctionLayout layout, Vector2 point, int first, out int index)
    {
        for (int place = 0; place < AuctionLayout.ClaimsInView; place++)
        {
            if (layout.ClaimButton(place).Contains(point))
            {
                index = first + place;
                return AuctionTarget.Claim;
            }
        }

        index = 0;
        return AuctionTarget.None;
    }
}
