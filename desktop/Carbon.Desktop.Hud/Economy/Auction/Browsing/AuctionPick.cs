// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Auction;

namespace Carbon.Desktop.Hud.Economy.Auction.Browsing;

/// <summary>
/// The listing the pane shows. On the search page it is the chosen one, else the first; on the own page only a chosen one,
/// since the pane holds the sale otherwise.
/// </summary>
internal static class AuctionPick
{
    public static AuctionEntry? Found(AuctionContents contents, AuctionViewState view) =>
        ById(contents.Found, view.Chosen) ?? (contents.Found.Count > 0 ? contents.Found[0] : null);

    public static AuctionEntry? Own(AuctionContents contents, AuctionViewState view) => ById(contents.Mine, view.ChosenOwn);

    private static AuctionEntry? ById(IReadOnlyList<AuctionEntry> entries, ulong id)
    {
        for (int i = 0; id != 0UL && i < entries.Count; i++)
        {
            if (entries[i].Id == id)
            {
                return entries[i];
            }
        }

        return null;
    }
}
