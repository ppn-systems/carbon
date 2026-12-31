// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Economy.Trade;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

[Collection("GameText")]
public sealed class TradeTitleTests
{
    [Theory]
    [InlineData(TraderKind.Merchant, "trade.title_merchant")]
    [InlineData(TraderKind.General, "trade.title_general")]
    [InlineData(TraderKind.Blacksmith, "trade.title_blacksmith")]
    [InlineData(TraderKind.OreBroker, "trade.title_ore_broker")]
    [InlineData(TraderKind.Provisioner, "trade.title_provisioner")]
    [InlineData(TraderKind.ScrollMerchant, "trade.title_scroll_merchant")]
    [InlineData(TraderKind.Innkeeper, "trade.title_innkeeper")]
    [InlineData(TraderKind.Angler, "trade.title_angler")]
    [InlineData(TraderKind.None, "trade.title_wanderer")]
    public void Title_MapsEveryTraderKindToLocalizedSpecialtyTitle(TraderKind kind, string expectedKey)
    {
        string title = TradeModalWidget.Title(kind);

        title.Should().Be(GameText.Get(expectedKey));
        title.Should().NotBeNullOrWhiteSpace();
        title.Should().NotBe(expectedKey);
    }

    [Fact]
    public void Title_AllSixTraderKindsHaveDistinctLocalizedTitles()
    {
        string[] titles =
        [
            TradeModalWidget.Title(TraderKind.Merchant),
            TradeModalWidget.Title(TraderKind.General),
            TradeModalWidget.Title(TraderKind.Blacksmith),
            TradeModalWidget.Title(TraderKind.OreBroker),
            TradeModalWidget.Title(TraderKind.Provisioner),
            TradeModalWidget.Title(TraderKind.ScrollMerchant),
        ];

        titles.Should().OnlyHaveUniqueItems();
    }
}
