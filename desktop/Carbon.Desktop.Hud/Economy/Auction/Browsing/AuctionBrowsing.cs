// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Contracts.Items.Auctions;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Economy.Auction.Browsing;

/// <summary>What to look at: the filters, the typed name, the pages and the claim box's rows. Each change asks the house again.</summary>
/// <param name="view">The window's own state.</param>
internal sealed class AuctionBrowsing(AuctionViewState view)
{
    /// <summary>Takes the choice the open list marks, or <paramref name="index"/>, and closes the list.</summary>
    public void Take(IWorldSession session, int index)
    {
        AuctionFilter open = view.Open;
        view.Open = AuctionFilter.None;
        if (AuctionFilterChoices.Take(open, index, view))
        {
            view.Chosen = 0UL;
            this.SearchFromFirstPage(session);
        }

        view.Touch();
    }

    public void Wheel(IWorldSession session, AuctionContents contents, int step)
    {
        if (view.Tab == AuctionTab.Search)
        {
            this.Turn(session, contents, step);
        }
        else if (view.Tab == AuctionTab.Claims)
        {
            _ = view.ClaimRows.Step(step);
        }
    }

    public void Turn(IWorldSession session, AuctionContents contents, int step)
    {
        int last = Math.Max(0, (contents.Total - 1) / AuctionLimits.PageSize);
        int page = Math.Clamp(contents.Page + step, 0, last);
        if (page != contents.Page)
        {
            view.Chosen = 0UL;
            this.Search(session, (ushort)page);
        }
    }

    public void SearchFromFirstPage(IWorldSession session)
    {
        view.Touch();
        this.Search(session, 0);
    }

    private void Search(IWorldSession session, ushort page) =>
        _ = session.Auction.TrySearch(new AuctionSearch(page, view.Category, view.Tier, view.Sort, Matching(session, view.Name.Text)));

    // Names are the client's language, so the client turns the typed words into item ids; id 0 matches nothing.
    private static IReadOnlyList<ushort> Matching(IWorldSession session, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        List<ushort> ids = new(AuctionLimits.MaxSearchItemIds);
        CompareInfo compare = CultureInfo.InvariantCulture.CompareInfo;
        foreach (ItemCatalogEntry item in session.Items.Rules.ItemCatalog.All)
        {
            if (item.Id <= ushort.MaxValue &&
                compare.IndexOf(session.Items.GetDisplayName(item.Id), text.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
            {
                ids.Add((ushort)item.Id);
                if (ids.Count == AuctionLimits.MaxSearchItemIds)
                {
                    break;
                }
            }
        }

        return ids.Count == 0 ? [0] : ids;
    }
}
