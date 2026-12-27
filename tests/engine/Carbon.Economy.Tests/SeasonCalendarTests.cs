// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.Contracts.Common.Seasons;
using Carbon.Economy.Seasons;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The shipped event calendar and festival goods (ADR-109 D1 to D3).</summary>
public sealed class SeasonCalendarTests
{
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(Path.Combine(AppContext.BaseDirectory, "config"));

    private static SeasonCalendar Calendar => s_economy.Seasons!;

    private static long VietnamTime(string value) =>
        DateTimeOffset.Parse(value + "+07:00", CultureInfo.InvariantCulture).ToUnixTimeSeconds();

    [Theory]
    [InlineData("2026-12-20T00:00:00", "2027-01-03T00:00:00", SeasonKind.Christmas)]
    [InlineData("2027-01-30T00:00:00", "2027-02-17T00:00:00", SeasonKind.Tet)]
    [InlineData("2027-10-20T00:00:00", "2027-11-03T00:00:00", SeasonKind.Halloween)]
    public void TryGetActive_AtTheEdgesInVietnamTime_StartsAndEndsToTheSecond(string start, string end, SeasonKind season)
    {
        Active(VietnamTime(start) - 1).Should().NotBe(season);
        Active(VietnamTime(start)).Should().Be(season);
        Active(VietnamTime(end) - 1).Should().Be(season);
        Active(VietnamTime(end)).Should().NotBe(season);
    }

    [Fact]
    public void Windows_AsShipped_NeverOverlapAndRunForTheirLength()
    {
        SeasonWindow[] windows = Calendar.Windows.ToArray();

        for (int i = 1; i < windows.Length; i++)
        {
            windows[i].StartUnix.Should().BeGreaterThanOrEqualTo(windows[i - 1].EndUnix);
        }

        foreach (SeasonWindow window in windows)
        {
            long days = (window.EndUnix - window.StartUnix) / 86_400L;
            days.Should().Be(window.Season == SeasonKind.Tet ? 18L : 14L, $"{window.Season} has a fixed length");
        }
    }

    [Fact]
    public void LoadFromJson_WithOverlappingEvents_Refuses()
    {
        const string json = """
            {"version":1,"tokenDropChance":0.08,"tokenLevelGap":5,"events":[
              {"season":"halloween","start":"2027-10-20","end":"2027-11-02"},
              {"season":"christmas","start":"2027-11-02","end":"2027-11-10"}]}
            """;

        Action load = () => SeasonCalendar.LoadFromJson(json);

        load.Should().Throw<InvalidDataException>().WithMessage("*overlap*");
    }

    [Fact]
    public void Windows_ReachAtLeastTwelveMonthsAheadForEveryEvent()
    {
        long horizon = TimeProvider.System.GetUtcNow().AddMonths(12).ToUnixTimeSeconds();

        foreach (SeasonKind season in Enum.GetValues<SeasonKind>().Where(k => k != SeasonKind.None))
        {
            Calendar.Windows.ToArray().Where(w => w.Season == season).Max(w => w.StartUnix).Should().BeGreaterThan(
                horizon, $"seasons.json needs more {season} dates: add the next years");
        }
    }

    [Fact]
    public void FullShop_OfEveryEvent_TakesAboutTenHoursOfHunting()
    {
        // The kill rate over all play in docs/balance/balance-report.md: fighting, mining and town together.
        const float killsPerHour = 70f;
        float tokensPerHour = killsPerHour * Calendar.TokenDropChance;

        foreach (SeasonKind season in Enum.GetValues<SeasonKind>().Where(k => k != SeasonKind.None))
        {
            int price = s_economy.Festivals!.Get(season)!.Offers.Sum(o => o.Tokens);
            (price / tokensPerHour).Should().BeInRange(8f, 12f, $"{season} is a ten hour shop");
        }
    }

    [Fact]
    public void FestivalGoods_AreNeverSoldToNpcsAndNeverBeatTheirOrdinaryCounterpart()
    {
        using JsonDocument foods = JsonDocument.Parse(ShippedConfig.Read("food.json"));
        Dictionary<string, float> nutrition = foods.RootElement.EnumerateArray().ToDictionary(
            f => f.GetProperty("itemId").GetString()!, f => f.GetProperty("nutrition").GetSingle());

        foreach (SeasonKind season in Enum.GetValues<SeasonKind>().Where(k => k != SeasonKind.None))
        {
            Festival festival = s_economy.Festivals!.Get(season)!;
            foreach (uint id in festival.Offers.Select(o => o.ItemId).Append(festival.TokenItemId))
            {
                ShippedConfig.Items.TryGet(id, out ItemCatalogEntry? item).Should().BeTrue();
                item!.BasePrice.Should().Be(0, $"{item.Code} must not turn tokens into gold");
                item.VendorBuyable.Should().BeFalse(item.Code);
                item.ArmorDefense.Should().Be(0f, item.Code);
                item.BonusHealth.Should().Be(0f, item.Code);
                item.HealHealth.Should().Be(0f, item.Code);
                item.RestoreMana.Should().Be(0f, item.Code);
                item.RestoreStamina.Should().Be(0f, item.Code);
                if (nutrition.TryGetValue(item.Code, out float food))
                {
                    food.Should().BeLessThanOrEqualTo(nutrition["roast_meat"], item.Code);
                }
            }
        }
    }

    private static SeasonKind Active(long unixSeconds) =>
        Calendar.TryGetActive(unixSeconds, out SeasonWindow window) ? window.Season : SeasonKind.None;
}
