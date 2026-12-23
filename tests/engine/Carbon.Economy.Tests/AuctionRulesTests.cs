// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Auction;
using Carbon.Economy.Config;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>Fee, tax and price range of the auction house (ADR-086 D3, D4).</summary>
public sealed class AuctionRulesTests
{
    [Theory]
    [InlineData(1L, 1L, 0L, 1L)]
    [InlineData(99L, 1L, 4L, 95L)]
    [InlineData(1_000L, 20L, 50L, 950L)]
    [InlineData(100_000_000L, 2_000_000L, 5_000_000L, 95_000_000L)]
    public void FeeTaxAndProceeds_WithTheShippedRates_RoundDownAndKeepTheMinimumFee(long price, long fee, long tax, long proceeds)
    {
        AuctionConfig config = ShippedConfig.Economy.Auction;

        Assert.Equal((fee, tax, proceeds), (AuctionRules.Fee(config, price), AuctionRules.Tax(config, price), AuctionRules.Proceeds(config, price)));
    }

    [Theory]
    [InlineData(0L, false)]
    [InlineData(1L, true)]
    [InlineData(100_000_000L, true)]
    [InlineData(100_000_001L, false)]
    [InlineData(long.MinValue, false)]
    public void IsPriceAllowed_AcceptsOnlyTheShippedRange(long price, bool allowed) =>
        Assert.Equal(allowed, AuctionRules.IsPriceAllowed(ShippedConfig.Economy.Auction, price));
}
