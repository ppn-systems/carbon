// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Auctions;

/// <summary>Wire bounds of the auction house (ADR-086). Server tunables are in <c>economy.json</c>.</summary>
public static class AuctionLimits
{
    /// <summary>Listings on one page.</summary>
    public const int PageSize = 20;

    /// <summary>Most item ids one name search sends.</summary>
    public const int MaxSearchItemIds = 64;

    /// <summary>Most claim box entries one status carries; the rest show once these are collected.</summary>
    public const int MaxClaimsShown = 40;

    /// <summary>Value of the category and tier filters that matches everything.</summary>
    public const byte Any = byte.MaxValue;
}
