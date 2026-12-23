// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>The words of the auction window (ADR-086).</summary>
public static class AuctionText
{
    /// <summary>Gets what the client says about an answer.</summary>
    public static string Reply(AuctionReply reply) => GameText.Get(reply.Result switch
    {
        AuctionResultCode.Ok => reply.Request switch
        {
            AuctionRequestKind.Create => "auction.done.listed",
            AuctionRequestKind.Buy => "auction.done.bought",
            AuctionRequestKind.Cancel => "auction.done.cancelled",
            AuctionRequestKind.Claim or AuctionRequestKind.Query or _ => "auction.done.claimed",
        },
        AuctionResultCode.Unavailable => "auction.error.unavailable",
        AuctionResultCode.OutOfReach => "auction.error.out_of_reach",
        AuctionResultCode.SlotChanged => "auction.error.slot_changed",
        AuctionResultCode.NotSellable => "auction.error.not_sellable",
        AuctionResultCode.PriceOutOfRange => "auction.error.price_out_of_range",
        AuctionResultCode.TooManyListings => "auction.error.too_many_listings",
        AuctionResultCode.NotEnoughGold => "auction.error.not_enough_gold",
        AuctionResultCode.BagFull => "auction.error.bag_full",
        AuctionResultCode.WalletFull => "auction.error.wallet_full",
        AuctionResultCode.OwnListing => "auction.error.own_listing",
        AuctionResultCode.ListingGone => "auction.error.listing_gone",
        AuctionResultCode.PriceChanged => "auction.error.price_changed",
        AuctionResultCode.StorageFailed => "auction.error.storage_failed",
        AuctionResultCode.Invalid or _ => "auction.error.invalid",
    });

    /// <summary>Gets the name of a category filter.</summary>
    public static string Category(byte category) => GameText.Get((ItemCategory)category switch
    {
        ItemCategory.Resource => "tooltip.category.material",
        ItemCategory.Consumable => "tooltip.category.consumable",
        ItemCategory.Tool => "tooltip.category.tool",
        ItemCategory.Weapon => "tooltip.category.weapon",
        ItemCategory.Armor => "tooltip.category.armor",
        ItemCategory.Accessory => "tooltip.category.accessory",
        ItemCategory.Placeable => "tooltip.category.placeable",
        ItemCategory.Quest => "tooltip.category.quest",
        ItemCategory.None or _ => "auction.filter.any_category",
    });

    /// <summary>Gets a gold amount with thousands separators.</summary>
    public static string Gold(long value) => value.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.');
}
