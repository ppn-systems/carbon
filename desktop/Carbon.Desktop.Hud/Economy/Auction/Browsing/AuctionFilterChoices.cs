// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Hud.Economy.Auction.Browsing;

/// <summary>What each filter offers, in the order of its list: the present choice, its words and how one is taken.</summary>
internal static class AuctionFilterChoices
{
    private const byte HighestTier = 6;
    private const int Categories = (int)ItemCategory.Quest - (int)ItemCategory.Resource + 1;

    public static int Count(AuctionFilter filter) => filter switch
    {
        AuctionFilter.Category => Categories + 1,
        AuctionFilter.Tier => HighestTier + 2,
        AuctionFilter.Sort => (int)AuctionSort.PriceDescending + 1,
        AuctionFilter.None or _ => 0,
    };

    /// <summary>Gets the place of the present choice.</summary>
    public static int Current(AuctionFilter filter, AuctionViewState view) => filter switch
    {
        AuctionFilter.Category => view.Category == ItemCategory.None ? 0 : view.Category - ItemCategory.Resource + 1,
        AuctionFilter.Tier => view.Tier == AuctionLimits.Any ? 0 : view.Tier + 1,
        AuctionFilter.Sort => (int)view.Sort,
        AuctionFilter.None or _ => 0,
    };

    /// <summary>Takes choice <paramref name="index"/>; returns whether it differs from what was chosen.</summary>
    public static bool Take(AuctionFilter filter, int index, AuctionViewState view)
    {
        if ((uint)index >= (uint)Count(filter) || index == Current(filter, view))
        {
            return false;
        }

        switch (filter)
        {
            case AuctionFilter.Category:
                view.Category = index == 0 ? ItemCategory.None : ItemCategory.Resource + (byte)(index - 1);
                break;
            case AuctionFilter.Tier:
                view.Tier = index == 0 ? AuctionLimits.Any : (byte)(index - 1);
                break;
            case AuctionFilter.Sort:
                view.Sort = (AuctionSort)index;
                break;
            case AuctionFilter.None:
            default:
                return false;
        }

        return true;
    }

    public static string Label(AuctionFilter filter, int index) => filter switch
    {
        AuctionFilter.Category => AuctionText.Category(index == 0 ? ItemCategory.None : ItemCategory.Resource + (byte)(index - 1)),
        AuctionFilter.Tier => index == 0 ? GameText.Get("auction.filter.any_tier") : GameText.Format("tooltip.tier", new TextArg("tier", index - 1)),
        AuctionFilter.Sort => GameText.Get((AuctionSort)index switch
        {
            AuctionSort.PriceAscending => "auction.sort.price_ascending",
            AuctionSort.PriceDescending => "auction.sort.price_descending",
            AuctionSort.EndingSoon or _ => "auction.sort.ending_soon",
        }),
        AuctionFilter.None or _ => string.Empty,
    };
}
