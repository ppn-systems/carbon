// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Economy.Auction.Selling;

/// <summary>What stands between the sale panel and listing.</summary>
internal enum AuctionSaleState : byte
{
    NoItem,
    NoPrice,
    PriceOutOfRange,
    Ready,
}
