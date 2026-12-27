// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Vendor;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>Which windows a place serves.</summary>
public sealed class StationOfferTests
{
    [Theory]
    [InlineData(true, true, true, true, true, true, 3)]
    [InlineData(false, true, false, true, false, true, 2)]
    [InlineData(false, false, true, false, false, true, 1)]
    [InlineData(true, false, false, true, true, false, 2)]
    [InlineData(false, false, false, false, false, false, 0)]
    public void Serving_APlace_OffersTheWindowsItServes(
        bool forge, bool station, bool smith, bool craft, bool enhance, bool repair, int count)
    {
        StationOffer offer = StationOffer.Serving(forge, station, smith);

        offer.Should().Be(new StationOffer(craft, enhance, repair));
        offer.Count.Should().Be(count);
        offer.IsSwitch.Should().Be(count > 1);
    }
}
